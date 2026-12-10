using System.Collections;
using TumbagPreso.Configuration;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace TumbagPreso.Gameplay
{
    /// <summary>Standing on its spot (hittable), knocked down and lying on the field, or carried back by the Taya.</summary>
    public enum CanState { Standing, Knocked, Carried }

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

        /// <summary>Server-controlled. The can can only be hit while Standing; the Taya cannot tag unless it is Standing.</summary>
        public NetworkVariable<CanState> State = new NetworkVariable<CanState>(CanState.Standing);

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
            State.OnValueChanged += OnStateChanged;
            ApplyVisuals(Type.Value);
            ApplyActive(IsActiveTarget.Value);
        }

        public override void OnNetworkDespawn()
        {
            Type.OnValueChanged -= OnTypeChanged;
            IsActiveTarget.OnValueChanged -= OnActiveChanged;
            HitCount.OnValueChanged -= OnHitCountChanged;
            State.OnValueChanged -= OnStateChanged;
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
            if (State.Value != CanState.Standing) return false; // a knocked-down can cannot be hit again

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Phase.Value != GamePhase.InRound) return false;
            if (thrower == null || thrower.Role.Value != PlayerRole.Runner) return false;

            int awarded = Points;
            HitCount.Value++;
            thrower.ServerAwardHit(awarded, gm.Settings.SpeedBonusPerHit);
            gm.ServerAnnounce("PLAYER " + thrower.PlayerNumber.Value + " HIT THE " + DisplayName.ToUpper() + "!  +" + awarded, 2.5f);
            StartCoroutine(KnockRoutine(thrower));
            return true;
        }

        // ---------------- Knock down and put back (server) ----------------

        private const float KnockDistance = 3f;      // how far a hit throws the can
        private const float KnockSeconds = 0.4f;     // flight time
        private const float CarryHeight = 0.9f;      // the carried can floats above the Taya
        private const float PlaceRadius = 0.8f;      // the Taya puts the can back when this close to its spot
        private Transform carrier;

        /// <summary>True when the can is standing on its spot (or not spawned yet).</summary>
        public bool IsStanding { get { return !IsSpawned || State.Value == CanState.Standing; } }

        /// <summary>Server only. Puts the can upright and clears any knock or carry (new round).</summary>
        public void ServerResetState()
        {
            if (!IsServer) return;
            StopAllCoroutines();
            carrier = null;
            State.Value = CanState.Standing;
            SetPose(transform.position, 0f);
            NetworkTransform nt = GetComponent<NetworkTransform>();
            if (nt != null) nt.Teleport(transform.position, Quaternion.identity, transform.localScale);
        }

        /// <summary>Server only. The Taya picks up the knocked-down can to carry it back to its spot.</summary>
        public bool ServerPickUpBy(Transform taya)
        {
            if (!IsServer || taya == null || State.Value != CanState.Knocked) return false;
            carrier = taya;
            State.Value = CanState.Carried;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.ServerAnnounce("THE TAYA IS CARRYING THE CAN BACK!", 2.5f);
            return true;
        }

        private IEnumerator KnockRoutine(PlayerController thrower)
        {
            State.Value = CanState.Knocked;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.ServerAnnounce("THE CAN WAS KNOCKED DOWN! THE TAYA MUST PUT IT BACK BEFORE TAGGING.", 3.5f);

            Vector2 start = transform.position;
            Vector2 away = thrower != null ? start - (Vector2)thrower.transform.position : Vector2.up;
            if (away.sqrMagnitude < 0.01f) away = Vector2.up;
            Vector2 dir = (Vector2)(Quaternion.Euler(0f, 0f, Random.Range(-35f, 35f)) * away.normalized);

            // Stop at the arena boundary instead of flying out of it.
            int mask = LayerMask.GetMask("Boundary", "Boundaries", "Wall", "Walls");
            if (mask == 0) mask = 1 << 11;
            float dist = KnockDistance;
            RaycastHit2D hit = Physics2D.Raycast(start, dir, KnockDistance + 0.6f, mask);
            if (hit.collider != null) dist = Mathf.Max(0.5f, hit.distance - 0.6f);
            Vector2 end = start + dir * dist;
            float spin = Random.value < 0.5f ? 540f : -540f;

            for (float t = 0f; t < KnockSeconds; t += Time.deltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / KnockSeconds, 2f);
                SetPose(Vector2.Lerp(start, end, k), spin * k);
                yield return null;
            }
            SetPose(end, 90f); // lying on its side
        }

        private void SetPose(Vector2 position, float zAngle)
        {
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, 0f, zAngle);
            Rigidbody2D body = GetComponent<Rigidbody2D>();
            if (body != null) { body.position = position; body.rotation = zAngle; }
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || State.Value != CanState.Carried) return;
            GameManager gm = GameManager.Instance;
            ArenaLayout layout = ArenaLayout.Instance;
            if (carrier == null || gm == null || layout == null || gm.Phase.Value != GamePhase.InRound) return;

            Vector2 spot = layout.CanSpawn;
            Vector2 c = carrier.position;
            if (Vector2.Distance(c, spot) <= PlaceRadius)
            {
                carrier = null;
                State.Value = CanState.Standing;
                SetPose(spot, 0f);
                ServerMoveTo(spot);
                gm.ServerAnnounce("THE CAN IS BACK UP - THE TAYA CAN TAG AGAIN!", 3f);
                return;
            }
            SetPose(c + Vector2.up * CarryHeight, 0f);
        }

        private void OnStateChanged(CanState previous, CanState current)
        {
            ApplyActive(IsActiveTarget.Value); // collider is only on while the can is standing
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
            if (hitCollider != null) hitCollider.enabled = active && State.Value == CanState.Standing;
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
