using Unity.Netcode;
using UnityEngine;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// Slipper pickup, all decided by the server.
    /// Runner: after a missed throw a pickup countdown (30s) starts. The runner must first step off the throwing line,
    /// then walk to their slipper to pick it up. If the countdown runs out the runner is eliminated.
    /// Taya: walking over a slipper lying on the field picks it up (one at a time).
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PickupSystem : NetworkBehaviour
    {
        public NetworkVariable<bool> IsPickupCountdown = new NetworkVariable<bool>(false);

        /// <summary>Server time at which the pickup countdown ends.</summary>
        public NetworkVariable<double> PickupEndServerTime = new NetworkVariable<double>(0.0);

        /// <summary>True once the runner has stepped off the throwing line after throwing.</summary>
        public NetworkVariable<bool> HasLeftLine = new NetworkVariable<bool>(false);

        private PlayerController player;
        private ThrowingSystem throwing;
        private TayaController taya;
        private bool awaitingLeaveLine;

        public float PickupSecondsRemaining
        {
            get
            {
                if (!IsSpawned || !IsPickupCountdown.Value) return 0f;
                return Mathf.Max(0f, (float)(PickupEndServerTime.Value - NetworkManager.ServerTime.Time));
            }
        }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            throwing = GetComponent<ThrowingSystem>();
            taya = GetComponent<TayaController>();
        }

        // ---------------- Calls from other server systems ----------------

        /// <summary>Server only. The runner's slipper just left their hand: they must leave the line before picking it up.</summary>
        public void ServerOnThrown()
        {
            if (!IsServer) return;
            HasLeftLine.Value = false;
            awaitingLeaveLine = true;
        }

        /// <summary>Server only. A throw ended without hitting the can: start the pickup countdown.</summary>
        public void ServerStartPickupCountdown()
        {
            if (!IsServer || player.IsEliminated.Value) return;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            if (gm.Phase.Value != GamePhase.InRound) return;

            PickupEndServerTime.Value = NetworkManager.ServerTime.Time + gm.Settings.PickupSeconds;
            IsPickupCountdown.Value = true;
        }

        public void ServerResetState()
        {
            if (!IsServer) return;
            IsPickupCountdown.Value = false;
            HasLeftLine.Value = false;
            awaitingLeaveLine = false;
        }

        public void ServerCancelCountdown()
        {
            if (!IsServer) return;
            IsPickupCountdown.Value = false;
            awaitingLeaveLine = false;
        }

        // ---------------- Server tick ----------------

        private void Update()
        {
            if (IsServer && IsSpawned) ServerTick();
        }

        private void ServerTick()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Phase.Value != GamePhase.InRound) return;

            if (player.Role.Value == PlayerRole.Runner) RunnerTick(gm);
            // The Taya cannot pick up slippers (TayaTick is intentionally not called).
        }

        private void RunnerTick(GameManager gm)
        {
            if (player.IsEliminated.Value)
            {
                if (IsPickupCountdown.Value) ServerCancelCountdown();
                return;
            }

            if (throwing == null || throwing.HasSlipper.Value) return; // slipper in hand: nothing to pick up

            ArenaLayout layout = ArenaLayout.Instance;
            if (layout == null) return;

            // Rule: the runner has to step off the throwing line first.
            if (awaitingLeaveLine && !layout.IsOnThrowingLine(transform.position))
            {
                HasLeftLine.Value = true;
                awaitingLeaveLine = false;
            }

            // Rule: if the countdown runs out, the runner is eliminated.
            if (IsPickupCountdown.Value && NetworkManager.ServerTime.Time >= PickupEndServerTime.Value)
            {
                player.ServerEliminate(EliminationReason.PickupTimeout);
                return;
            }

            // Retrieval: own slipper, lying on the field, runner already off the line and close enough.
            SlipperController own = throwing.OwnSlipper;
            if (own == null || !own.IsSpawned || own.State.Value != SlipperState.Resting) return;
            if (!HasLeftLine.Value) return;
            if (Vector2.Distance(transform.position, own.transform.position) > gm.Settings.PickupRadius) return;

            throwing.ServerGiveSlipper(own);
            ServerCancelCountdown();
        }

        private void TayaTick(GameManager gm)
        {
            if (taya == null || taya.IsArmed.Value) return; // the Taya holds one slipper at a time

            foreach (SlipperController slipper in SlipperController.All)
            {
                if (slipper == null || !slipper.IsSpawned || slipper.State.Value != SlipperState.Resting) continue;
                if (Vector2.Distance(transform.position, slipper.transform.position) > gm.Settings.PickupRadius) continue;

                taya.ServerArm(slipper);
                return;
            }
        }
    }
}
