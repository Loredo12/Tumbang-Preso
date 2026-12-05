using System;
using System.Collections.Generic;
using TMPro;
using TumbagPreso.Multiplayer;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// Server-authoritative 2D movement. The owning client only sends its input direction;
    /// the server clamps it, moves the Rigidbody2D, and NetworkTransform replicates the position.
    /// Also tracks every spawned player (on every peer) and shows the player number above the square.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class PlayerController : NetworkBehaviour
    {
        private static readonly Color[] Palette =
        {
            new Color(0.90f, 0.30f, 0.30f), new Color(0.30f, 0.60f, 0.95f), new Color(0.35f, 0.80f, 0.40f),
            new Color(0.95f, 0.75f, 0.20f), new Color(0.70f, 0.40f, 0.90f), new Color(0.95f, 0.55f, 0.75f),
            new Color(0.25f, 0.80f, 0.75f), new Color(0.95f, 0.55f, 0.20f), new Color(0.60f, 0.45f, 0.30f),
            new Color(0.85f, 0.85f, 0.90f)
        };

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

        /// <summary>Server-written movement speed (speed bonuses are added here in later phases).</summary>
        public NetworkVariable<float> MoveSpeed = new NetworkVariable<float>(5f);

        /// <summary>Server-written. While true the player stands still (used in the lobby).</summary>
        public NetworkVariable<bool> MovementLocked = new NetworkVariable<bool>(false);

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

            PlayerNumber.OnValueChanged += OnPlayerNumberChanged;
            ApplyAppearance(PlayerNumber.Value);
            gameObject.name = "Player_" + OwnerClientId;

            if (!All.Contains(this)) All.Add(this);
            Spawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            PlayerNumber.OnValueChanged -= OnPlayerNumberChanged;
            All.Remove(this);
            Despawned?.Invoke(this);
        }

        /// <summary>Server only. Locks or unlocks movement (the player is also stopped immediately when locked).</summary>
        public void SetMovementLocked(bool locked)
        {
            if (!IsServer) return;
            MovementLocked.Value = locked;
            if (locked) serverMoveInput = Vector2.zero;
        }

        private void OnPlayerNumberChanged(int previous, int current)
        {
            ApplyAppearance(current);
        }

        private void ApplyAppearance(int number)
        {
            render.color = GetColor(number);
            if (numberLabel != null) numberLabel.text = number > 0 ? number.ToString() : string.Empty;
        }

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
