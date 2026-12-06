using System;
using System.Collections.Generic;
using TMPro;
using TumbagPreso.Multiplayer;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// Server-authoritative 2D movement. The owning client only sends its input direction;
    /// the server clamps it, moves the Rigidbody2D, and NetworkTransform replicates the position.
    /// Also tracks every spawned player (on every peer), the player's role, and shows the player number above the square.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class PlayerController : NetworkBehaviour
    {
        private static readonly Color[] Palette =
        {
            new Color(0.55f, 0.85f, 0.25f), new Color(0.30f, 0.60f, 0.95f), new Color(0.20f, 0.65f, 0.35f),
            new Color(0.95f, 0.75f, 0.20f), new Color(0.70f, 0.40f, 0.90f), new Color(0.95f, 0.55f, 0.75f),
            new Color(0.25f, 0.80f, 0.75f), new Color(0.95f, 0.55f, 0.20f), new Color(0.60f, 0.45f, 0.30f),
            new Color(0.85f, 0.85f, 0.90f)
        };

        /// <summary>The Taya always uses this color; runners use their numbered palette color.</summary>
        public static readonly Color TayaColor = new Color(0.95f, 0.08f, 0.08f);

        /// <summary>Every spawned player on this peer.</summary>
        public static readonly List<PlayerController> All = new List<PlayerController>();
        public static event Action<PlayerController> Spawned;
        public static event Action<PlayerController> Despawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            Spawned = null;
            Despawned = null;
        }

        public static Color GetColor(int number)
        {
            return number > 0 ? Palette[(number - 1) % Palette.Length] : Color.white;
        }

        /// <summary>1-10, assigned by the server. 0 = not assigned yet.</summary>
        public NetworkVariable<int> PlayerNumber = new NetworkVariable<int>(0);

        /// <summary>None in the lobby; Taya or Runner after the can has chosen. Written by the server only.</summary>
        public NetworkVariable<PlayerRole> Role = new NetworkVariable<PlayerRole>(PlayerRole.None);

        /// <summary>Server-written movement speed (speed bonuses are added here in later phases).</summary>
        public NetworkVariable<float> MoveSpeed = new NetworkVariable<float>(5f);

        /// <summary>Server-written. While true the player stands still (used in the lobby).</summary>
        public NetworkVariable<bool> MovementLocked = new NetworkVariable<bool>(false);

        /// <summary>Points earned by hitting the can. Written by the server only.</summary>
        public NetworkVariable<int> Points = new NetworkVariable<int>(0);

        [SerializeField] private float baseMoveSpeed = 5f;

        private Rigidbody2D body;
        private SpriteRenderer render;
        private TMP_Text numberLabel;
        private Vector2 serverMoveInput;
        private Vector2 lastSentInput;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            render = GetComponent<SpriteRenderer>();
            numberLabel = GetComponentInChildren<TMP_Text>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                int slot = NetworkManagerSetup.Instance.GetOrAssignSlot(OwnerClientId);
                PlayerNumber.Value = slot + 1;
                MoveSpeed.Value = baseMoveSpeed;
            }

            PlayerNumber.OnValueChanged += OnAppearanceValueChanged;
            Role.OnValueChanged += OnRoleChanged;
            ApplyAppearance();
            gameObject.name = "Player_" + OwnerClientId;

            if (!All.Contains(this)) All.Add(this);
            Spawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            PlayerNumber.OnValueChanged -= OnAppearanceValueChanged;
            Role.OnValueChanged -= OnRoleChanged;
            All.Remove(this);
            Despawned?.Invoke(this);
        }

        // ---------------- Server-side control ----------------

        /// <summary>Server only. Locks or unlocks movement (the player is also stopped immediately when locked).</summary>
        public void SetMovementLocked(bool locked)
        {
            if (!IsServer) return;
            MovementLocked.Value = locked;
            if (locked) serverMoveInput = Vector2.zero;
        }

        /// <summary>Server only. Sets the role for everyone.</summary>
        public void ServerSetRole(PlayerRole role)
        {
            if (!IsServer) return;
            Role.Value = role;
        }

        /// <summary>Server only. Instantly moves the player (no interpolation glide on clients).</summary>
        public void ServerTeleport(Vector2 position)
        {
            if (!IsServer) return;

            serverMoveInput = Vector2.zero;
            body.linearVelocity = Vector2.zero;
            body.position = position;
            transform.position = position;
            GetComponent<NetworkTransform>().Teleport(position, transform.rotation, transform.localScale);
        }

        /// <summary>Server only. Adds can points and the speed bonus for a validated hit.</summary>
        public void ServerAwardHit(int pointsAwarded, float speedBonus)
        {
            if (!IsServer) return;
            Points.Value += pointsAwarded;
            MoveSpeed.Value += speedBonus;
        }

        /// <summary>Server only. Resets points and speed at the start of a round.</summary>
        public void ServerResetStats()
        {
            if (!IsServer) return;
            Points.Value = 0;
            MoveSpeed.Value = baseMoveSpeed;
        }

        // ---------------- Appearance ----------------

        private void OnAppearanceValueChanged(int previous, int current)
        {
            ApplyAppearance();
        }

        private void OnRoleChanged(PlayerRole previous, PlayerRole current)
        {
            ApplyAppearance();
        }

        private void ApplyAppearance()
        {
            int number = PlayerNumber.Value;
            bool taya = Role.Value == PlayerRole.Taya;

            render.color = taya ? TayaColor : GetColor(number);
            if (numberLabel != null)
            {
                numberLabel.text = number <= 0 ? string.Empty : (taya ? "TAYA " + number : number.ToString());
                numberLabel.color = taya ? new Color(1f, 0.9f, 0.2f) : Color.white;
            }
        }

        // ---------------- Input / movement ----------------

        private void Update()
        {
            if (!IsSpawned || !IsOwner || !Application.isFocused) return;

            Vector2 input = MovementLocked.Value ? Vector2.zero : ReadInput();
            if (input != lastSentInput)
            {
                lastSentInput = input;
                SubmitMoveInputRpc(input);
            }
        }

        private static Vector2 ReadInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return Vector2.zero;

            float x = 0f, y = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            return new Vector2(x, y).normalized;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SubmitMoveInputRpc(Vector2 input)
        {
            // Never trust the client: reject invalid values and clamp the magnitude.
            if (float.IsNaN(input.x) || float.IsNaN(input.y) || float.IsInfinity(input.x) || float.IsInfinity(input.y)) return;
            serverMoveInput = Vector2.ClampMagnitude(input, 1f);
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer) return;
            body.linearVelocity = MovementLocked.Value ? Vector2.zero : serverMoveInput * MoveSpeed.Value;
        }
    }
}
