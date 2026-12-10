using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// Aiming and throwing for runners. A runner who holds a slipper and stands on the throwing line starts an aiming
    /// window (5s, one second less every minute, never below 1s). The owner aims with the mouse and throws with
    /// click or SPACE; if the window runs out the server throws automatically in the last aimed direction.
    /// The client only sends a direction; the server validates everything and launches the slipper.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class ThrowingSystem : NetworkBehaviour
    {
        public NetworkVariable<bool> HasSlipper = new NetworkVariable<bool>(false);
        public NetworkVariable<bool> IsAiming = new NetworkVariable<bool>(false);

        /// <summary>Server time at which the current aiming window ends.</summary>
        public NetworkVariable<double> AimEndServerTime = new NetworkVariable<double>(0.0);

        private PlayerController player;
        private Transform aimPivot;
        private SlipperController slipper;
        private Vector2 serverAimDirection = Vector2.up;
        private Vector2 lastSentAim;
        private float nextAimSend;

        public float AimSecondsRemaining
        {
            get
            {
                if (!IsSpawned || !IsAiming.Value) return 0f;
                return Mathf.Max(0f, (float)(AimEndServerTime.Value - NetworkManager.ServerTime.Time));
            }
        }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            aimPivot = transform.Find("AimPivot");
        }

        public override void OnNetworkSpawn()
        {
            IsAiming.OnValueChanged += OnAimingChanged;
            UpdateAimVisual();
        }

        public override void OnNetworkDespawn()
        {
            IsAiming.OnValueChanged -= OnAimingChanged;
        }

        private void OnAimingChanged(bool previous, bool current)
        {
            lastSentAim = Vector2.zero;
            UpdateAimVisual();
        }

        private void UpdateAimVisual()
        {
            // The aim line is only shown to the player who is aiming.
            if (aimPivot != null) aimPivot.gameObject.SetActive(IsOwner && IsAiming.Value);
        }

        // ---------------- Server logic ----------------

        /// <summary>Server only. Hands a slipper to this runner (used at round start and when a slipper comes back).</summary>
        public void ServerGiveSlipper(SlipperController newSlipper)
        {
            if (!IsServer || newSlipper == null) return;
            slipper = newSlipper;
            slipper.ServerAttachTo(player);
            HasSlipper.Value = true;
            ServerExposed = ServerHasThrown; // picking the slipper up again after a throw opens the tag window
            IsAiming.Value = false;
        }

        /// <summary>This runner's own slipper (server only).</summary>
        public SlipperController OwnSlipper { get { return slipper; } }

        /// <summary>Server only. True once this runner has thrown the slipper at least once this round. Used by the tag rules.</summary>
        public bool ServerHasThrown { get; private set; }

        /// <summary>
        /// Server only. True from the moment the runner picks their slipper up again after a throw until they get back to the
        /// throwing line / safe zone (or throw again). Only an exposed runner can be tagged.
        /// </summary>
        public bool ServerExposed { get; private set; }

        /// <summary>Server only. The runner is safe again (reached the line or the safe zone).</summary>
        public void ServerCloseExposure()
        {
            if (IsServer) ServerExposed = false;
        }

        /// <summary>Server only. Clears the slipper and aiming state (new round or back in the lobby).</summary>
        public void ServerResetState()
        {
            if (!IsServer) return;
            ServerHasThrown = false;
            ServerExposed = false;
            slipper = null;
            HasSlipper.Value = false;
            IsAiming.Value = false;
        }

        /// <summary>Server only. An eliminated runner can no longer aim; a slipper still in their hand is removed.</summary>
        public void ServerOnEliminated()
        {
            if (!IsServer) return;

            IsAiming.Value = false;
            if (slipper != null && HasSlipper.Value && slipper.State.Value == SlipperState.Held)
            {
                HasSlipper.Value = false;
                slipper.NetworkObject.Despawn(true);
                slipper = null;
            }
        }

        private void ServerTick()
        {
            GameManager gm = GameManager.Instance;
            bool roundRunning = gm != null && gm.Phase.Value == GamePhase.InRound;
            bool canAim = roundRunning && player.Role.Value == PlayerRole.Runner && !player.IsEliminated.Value && HasSlipper.Value && slipper != null;
            bool onLine = canAim && ArenaLayout.Instance != null && ArenaLayout.Instance.IsOnThrowingLine(transform.position);
            // Aiming starts on the line, but a small tolerance keeps it alive when the runner is nudged a few centimetres off the edge
            // (bumped by another player, or standing right on the border of the 0.9-unit-thick zone).
            float tolerance = gm != null ? gm.Settings.ThrowLineTolerance : 0f;
            bool nearLine = canAim && ArenaLayout.Instance != null && ArenaLayout.Instance.IsNearThrowingLine(transform.position, tolerance);

            if (!IsAiming.Value)
            {
                if (onLine) ServerStartAiming(gm);
                return;
            }

            if (!nearLine)
            {
                IsAiming.Value = false; // stepped off the line or lost the slipper: aiming is cancelled
                return;
            }

            if (NetworkManager.ServerTime.Time >= AimEndServerTime.Value)
                ServerThrow(serverAimDirection); // time is up: throw automatically
        }

        private void ServerStartAiming(GameManager gm)
        {
            float seconds = gm.Settings.GetAimSeconds(gm.ElapsedSeconds);
            serverAimDirection = Vector2.up;
            AimEndServerTime.Value = NetworkManager.ServerTime.Time + seconds;
            IsAiming.Value = true;
        }

        private bool ServerThrow(Vector2 direction)
        {
            if (!IsServer || !IsAiming.Value || !HasSlipper.Value || slipper == null) return false;
            if (!IsValidDirection(direction)) direction = serverAimDirection;

            direction.Normalize();
            float speed = GameManager.Instance.Settings.ThrowSpeed;

            IsAiming.Value = false;
            HasSlipper.Value = false;
            ServerHasThrown = true;
            ServerExposed = false;
            slipper.ServerLaunch(transform.position, direction, speed, player);
            PickupSystem pickup = GetComponent<PickupSystem>();
            if (pickup != null) pickup.ServerOnThrown();
            return true;
        }

        private static bool IsValidDirection(Vector2 d)
        {
            return !float.IsNaN(d.x) && !float.IsNaN(d.y) && !float.IsInfinity(d.x) && !float.IsInfinity(d.y) && d.sqrMagnitude > 0.0001f;
        }

        // ---------------- Client -> server requests ----------------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void SubmitAimRpc(Vector2 direction)
        {
            if (!IsAiming.Value || !IsValidDirection(direction)) return;
            serverAimDirection = direction.normalized;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void RequestThrowRpc(Vector2 direction)
        {
            // Every condition is re-checked on the server; the client cannot throw out of turn.
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Phase.Value != GamePhase.InRound) return;
            if (player.Role.Value != PlayerRole.Runner || !HasSlipper.Value || !IsAiming.Value) return;
            if (ArenaLayout.Instance == null || !ArenaLayout.Instance.IsNearThrowingLine(transform.position, gm.Settings.ThrowLineTolerance)) return;
            if (NetworkManager.ServerTime.Time > AimEndServerTime.Value + 0.25) return;

            ServerThrow(direction);
        }

        // ---------------- Owner input ----------------

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) ServerTick();
            if (IsOwner) UpdateOwnerAiming();
        }

        private void UpdateOwnerAiming()
        {
            if (!IsAiming.Value || !Application.isFocused) return;

            Vector2 direction;
            if (!TryGetAimDirection(out direction)) return;

            if (aimPivot != null)
                aimPivot.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);

            if (Time.unscaledTime >= nextAimSend && Vector2.Angle(direction, lastSentAim) > 0.5f)
            {
                lastSentAim = direction;
                nextAimSend = Time.unscaledTime + 0.1f;
                SubmitAimRpc(direction);
            }

            if (ThrowPressed()) RequestThrowRpc(direction);
        }

        private bool TryGetAimDirection(out Vector2 direction)
        {
            direction = Vector2.zero;
            Camera cam = Camera.main;
            Mouse mouse = Mouse.current;
            if (cam == null || mouse == null) return false;

            Vector2 screen = mouse.position.ReadValue();
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            Vector2 d = (Vector2)world - (Vector2)transform.position;
            if (d.sqrMagnitude < 0.04f) return false;

            direction = d.normalized;
            return true;
        }

        private static bool ThrowPressed()
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            return (mouse != null && mouse.leftButton.wasPressedThisFrame) || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame);
        }
    }
}
