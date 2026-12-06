using System.Collections;
using TumbagPreso.Configuration;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// A can on the arena. The type (Normal / Gold / Diamond) is server-controlled and synchronized and drives the
    /// color and point value from GameSettings. Only the active can of a round can be hit; the server validates every hit.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class CanController : NetworkBehaviour
    {
        [SerializeField] private GameSettings settings;
        [SerializeField] private CanType defaultType = CanType.Normal;

        public NetworkVariable<CanType> Type = new NetworkVariable<CanType>(CanType.Normal);

        /// <summary>Only the active can is visible and hittable during a round.</summary>
        public NetworkVariable<bool> IsActiveTarget = new NetworkVariable<bool>(true);

        /// <summary>Number of validated hits on this can (synced, used for the hit flash).</summary>
        public NetworkVariable<int> HitCount = new NetworkVariable<int>(0);

        private SpriteRenderer render;
        private Collider2D hitCollider;

        public CanType ConfiguredType { get { return defaultType; } }

        /// <summary>The synchronized type once spawned; the configured default type before that.</summary>
        public CanType CurrentType
        {
            get { return IsSpawned ? Type.Value : defaultType; }
        }

        public int Points
        {
            get { return settings != null ? settings.GetCan(CurrentType).points : 0; }
        }

        public string DisplayName
        {
            get { return settings != null ? settings.GetCan(CurrentType).displayName : CurrentType.ToString(); }
        }

        private void Awake()
        {
            render = GetComponent<SpriteRenderer>();
            hitCollider = GetComponent<Collider2D>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) Type.Value = defaultType;
            Type.OnValueChanged += OnTypeChanged;
            IsActiveTarget.OnValueChanged += OnActiveChanged;
            HitCount.OnValueChanged += OnHitCountChanged;
            ApplyVisuals(Type.Value);
            ApplyActive(IsActiveTarget.Value);
        }

        public override void OnNetworkDespawn()
        {
            Type.OnValueChanged -= OnTypeChanged;
            IsActiveTarget.OnValueChanged -= OnActiveChanged;
            HitCount.OnValueChanged -= OnHitCountChanged;
        }

        // ---------------- Server control ----------------

        /// <summary>Server only. Changes the can type for everyone.</summary>
        public void ServerSetType(CanType newType)
        {
            if (!IsServer) return;
            Type.Value = newType;
        }

        /// <summary>Server only. Shows or hides the can (and enables or disables its collider) for everyone.</summary>
        public void ServerSetActiveTarget(bool active)
        {
            if (!IsServer) return;
            IsActiveTarget.Value = active;
        }

        /// <summary>Server only. Moves the can instantly.</summary>
        public void ServerMoveTo(Vector2 position)
        {
            if (!IsServer) return;
            var body = GetComponent<Rigidbody2D>();
            if (body != null) body.position = position;
            transform.position = position;
            var nt = GetComponent<NetworkTransform>();
            if (nt != null) nt.Teleport(position, transform.rotation, transform.localScale);
        }

        /// <summary>
        /// Server only. Validates and registers a hit by a thrown slipper. Awards the can's points and the speed bonus.
        /// Returns false when the hit is not valid (inactive can, round not running, thrower is not a runner).
        /// </summary>
        public bool ServerRegisterHit(PlayerController thrower)
        {
            if (!IsServer || !IsActiveTarget.Value) return false;

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Phase.Value != GamePhase.InRound) return false;
            if (thrower == null || thrower.Role.Value != PlayerRole.Runner) return false;

            int awarded = Points;
            HitCount.Value++;
            thrower.ServerAwardHit(awarded, gm.Settings.SpeedBonusPerHit);
            gm.ServerAnnounce("PLAYER " + thrower.PlayerNumber.Value + " HIT THE " + DisplayName.ToUpper() + "!  +" + awarded, 2.5f);
            return true;
        }

        // ---------------- Visuals ----------------

        private void OnTypeChanged(CanType previous, CanType current)
        {
            ApplyVisuals(current);
        }

        private void OnActiveChanged(bool previous, bool current)
        {
            ApplyActive(current);
        }

        private void OnHitCountChanged(int previous, int current)
        {
            if (current > previous) StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            if (render != null) render.color = Color.white;
            yield return new WaitForSeconds(0.15f);
            ApplyVisuals(Type.Value);
        }

        private void ApplyActive(bool active)
        {
            if (render == null) render = GetComponent<SpriteRenderer>();
            if (hitCollider == null) hitCollider = GetComponent<Collider2D>();
            if (render != null) render.enabled = active;
            if (hitCollider != null) hitCollider.enabled = active;
        }

        private void ApplyVisuals(CanType type)
        {
            if (render == null) render = GetComponent<SpriteRenderer>();
            if (render != null && settings != null) render.color = settings.GetCan(type).color;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            ApplyVisuals(defaultType);
        }
#endif
    }
}
