using Unity.Netcode;
using UnityEngine;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// The Taya's catching rules. The Taya does not need a slipper to tag: touching a runner who is exposed eliminates them.
    /// Entirely server-decided from player positions, so clients cannot fake a tag. A slipper icon shows everyone
    /// when the Taya is armed.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class TayaController : NetworkBehaviour
    {
        /// <summary>True while the Taya holds a slipper.</summary>
        public NetworkVariable<bool> IsArmed = new NetworkVariable<bool>(false);

        private const float TouchTolerance = 0.03f; // players count as touching when the gap is this small or less
        private Collider2D myCollider;
        private PlayerController player;
        private Transform heldIcon;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            heldIcon = transform.Find("HeldSlipper");
        }

        public override void OnNetworkSpawn()
        {
            IsArmed.OnValueChanged += OnArmedChanged;
            ApplyIcon(IsArmed.Value);
        }

        public override void OnNetworkDespawn()
        {
            IsArmed.OnValueChanged -= OnArmedChanged;
        }

        private void OnArmedChanged(bool previous, bool current)
        {
            ApplyIcon(current);
        }

        private void ApplyIcon(bool armed)
        {
            if (heldIcon != null) heldIcon.gameObject.SetActive(armed);
        }

        /// <summary>Server only. The Taya drops the slipper state (new round or back in the lobby).</summary>
        public void ServerResetState()
        {
            if (!IsServer) return;
            IsArmed.Value = false;
        }

        /// <summary>Server only. The Taya picks up a slipper lying on the field.</summary>
        public void ServerArm(SlipperController slipper)
        {
            if (!IsServer || IsArmed.Value || slipper == null) return;
            slipper.ServerAttachTo(player);
            IsArmed.Value = true;
        }

        private void Update()
        {
            if (IsServer && IsSpawned) ServerTick();
        }

        private void ServerTick()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Phase.Value != GamePhase.InRound) return;
            if (player.Role.Value != PlayerRole.Taya) return;
            ServerHandleCan();
            ServerCloseExposureInSafeZone();
            if (!IsCanStanding()) return; // the can was knocked down: no tagging until the Taya has put it back

            float radius = gm.Settings.TagRadius;
            foreach (PlayerController runner in PlayerController.All)
            {
                if (runner.Role.Value != PlayerRole.Runner || runner.IsEliminated.Value) continue;

                if (!CanBeTagged(runner)) continue;
                if (IsTouching(runner, radius))
                    runner.ServerEliminate(EliminationReason.Tagged); // can only succeed once per runner
            }
        }
        private const float CanPickupReach = 1.05f; // the Taya picks up a knocked-down can when this close

        private CanController ActiveCan()
        {
            ArenaLayout layout = ArenaLayout.Instance;
            if (layout == null) return null;
            foreach (CanController c in layout.Cans)
                if (c != null && c.IsSpawned && c.IsActiveTarget.Value) return c;
            return null;
        }

        private bool IsCanStanding()
        {
            CanController c = ActiveCan();
            return c == null || c.IsStanding;
        }

        /// <summary>The Taya picks up a knocked-down can by walking into it, then carries it back to its spot.</summary>
        private void ServerHandleCan()
        {
            CanController c = ActiveCan();
            if (c == null || c.State.Value != CanState.Knocked) return;
            Vector2 d = c.transform.position - transform.position;
            if (Mathf.Abs(d.x) <= CanPickupReach && Mathf.Abs(d.y) <= CanPickupReach) c.ServerPickUpBy(transform);
        }

        /// <summary>A runner on the throwing line or behind it (the home side) is safe.</summary>
        private bool IsInSafeZone(PlayerController runner)
        {
            ArenaLayout layout = ArenaLayout.Instance;
            if (layout == null || layout.ThrowingLine == null) return false;
            Vector2 pos = runner.transform.position;
            return layout.IsNearThrowingLine(pos, SafeLineMargin) || pos.y <= layout.ThrowingLine.position.y;
        }

        /// <summary>Once a runner is back on the line or in the safe zone they cannot be tagged until they throw and pick up again.</summary>
        private void ServerCloseExposureInSafeZone()
        {
            foreach (PlayerController runner in PlayerController.All)
            {
                if (runner.Role.Value != PlayerRole.Runner || runner.IsEliminated.Value) continue;
                ThrowingSystem throwing = runner.GetComponent<ThrowingSystem>();
                if (throwing != null && throwing.ServerExposed && IsInSafeZone(runner)) throwing.ServerCloseExposure();
            }
        }

        private const float SafeLineMargin = 0.4f; // a runner whose square touches the throwing line counts as on it

        /// <summary>
        /// Tag rules for a runner (server only). A runner can be tagged only when ALL of these are true:
        /// 1) they have already thrown their slipper this round, 2) they are holding their slipper again after picking it up,
        /// 3) they are not on the throwing line and not behind it (the runners' safe home side). So runners who have not thrown yet,
        /// runners still looking for their slipper, and runners on or past the line cannot be tagged.
        /// </summary>
        private bool CanBeTagged(PlayerController runner)
        {
            ThrowingSystem throwing = runner.GetComponent<ThrowingSystem>();
            if (throwing == null || !throwing.ServerExposed || !throwing.HasSlipper.Value) return false;

            ArenaLayout layout = ArenaLayout.Instance;
            if (layout == null || layout.ThrowingLine == null) return true;

            Vector2 pos = runner.transform.position;
            if (layout.IsNearThrowingLine(pos, SafeLineMargin)) return false;   // on the line
            if (pos.y <= layout.ThrowingLine.position.y) return false;          // past the line, on the home side
            return true;
        }

        /// <summary>True when the two player squares actually touch (colliders in contact or overlapping).
        /// Falls back to the old distance check only if a collider is missing.</summary>
        private bool IsTouching(PlayerController runner, float fallbackRadius)
        {
            if (myCollider == null) myCollider = GetComponent<Collider2D>();
            Collider2D other = runner.GetComponent<Collider2D>();
            if (myCollider != null && other != null && myCollider.enabled && other.enabled)
            {
                ColliderDistance2D cd = myCollider.Distance(other);
                return cd.isOverlapped || cd.distance <= TouchTolerance;
            }
            Vector2 d = runner.transform.position - transform.position;
            return Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) <= fallbackRadius;
        }

    }
}
