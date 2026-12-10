using System.Linq;
using TMPro;
using TumbagPreso.Configuration;
using TumbagPreso.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace TumbagPreso.UI
{
    /// <summary>
    /// The in-round HUD of the local player: round timer, role indicator, runners left, can type, Taya status,
    /// aiming countdown, pickup countdown, personal stats and a hint line. Everything is read from synchronized
    /// objects, so every player sees the same numbers. (The scoreboard and the results screen are separate components.)
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        [SerializeField] private GameObject hudRoot;

        [Header("Top left")]
        [SerializeField] private Image rolePanel;
        [SerializeField] private TMP_Text roleText;
        [SerializeField] private TMP_Text runnersLeftText;
        [SerializeField] private Image canSwatch;
        [SerializeField] private TMP_Text canText;
        [SerializeField] private TMP_Text tayaStatusText;

        [Header("Top right")]
        [SerializeField] private TMP_Text timerText;

        [Header("Bottom")]
        [SerializeField] private GameObject aimPanel;
        [SerializeField] private TMP_Text aimText;
        [SerializeField] private GameObject pickupPanel;
        [SerializeField] private TMP_Text pickupText;
        [SerializeField] private TMP_Text statsText;
        [SerializeField] private TMP_Text hintText;

        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.25f);
        private static readonly Color WarnColor = new Color(1f, 0.55f, 0.2f);
        private static readonly Color DangerColor = new Color(1f, 0.25f, 0.25f);
        private static readonly Color SoftColor = new Color(0.75f, 0.80f, 0.90f);
        private static readonly Color RunnerPanelColor = new Color(0.12f, 0.32f, 0.72f, 0.92f);
        private static readonly Color TayaPanelColor = new Color(0.72f, 0.10f, 0.10f, 0.92f);
        private static readonly Color OutPanelColor = new Color(0.30f, 0.30f, 0.33f, 0.92f);
        private static readonly Color NeutralPanelColor = new Color(0.04f, 0.06f, 0.10f, 0.85f);

        private float nextRefresh;

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            bool show = gm != null && (gm.Phase.Value == GamePhase.InRound || gm.Phase.Value == GamePhase.RoundEnded);
            SetActive(hudRoot, show);
            if (!show) return;

            PlayerController local = PlayerController.All.FirstOrDefault(p => p.IsLocalPlayer);
            ThrowingSystem throwing = local != null ? local.GetComponent<ThrowingSystem>() : null;
            PickupSystem pickup = local != null ? local.GetComponent<PickupSystem>() : null;

            UpdateTimer(gm);
            UpdateCountdowns(gm, local, throwing, pickup);

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            RefreshPanels(gm, local, throwing, pickup);
        }

        // ---------------- Every frame ----------------

        private void UpdateTimer(GameManager gm)
        {
            if (timerText == null) return;
            double remaining = gm.RemainingSeconds;
            timerText.text = "TIME " + GameManager.FormatClock(remaining);
            timerText.color = (gm.Phase.Value == GamePhase.InRound && remaining <= 60.0) ? DangerColor : Color.white;
        }

        private void UpdateCountdowns(GameManager gm, PlayerController local, ThrowingSystem throwing, PickupSystem pickup)
        {
            bool inRound = gm.Phase.Value == GamePhase.InRound;
            bool alive = local != null && !local.IsEliminated.Value;
            bool aiming = inRound && alive && throwing != null && throwing.IsAiming.Value;
            bool picking = inRound && alive && !aiming && pickup != null && pickup.IsPickupCountdown.Value;

            SetActive(aimPanel, aiming);
            SetActive(pickupPanel, picking);

            if (aiming && aimText != null)
            {
                aimText.color = GoldColor;
                aimText.text = "AIM TIME: " + throwing.AimSecondsRemaining.ToString("0.0");
            }
            else if (picking && pickupText != null)
            {
                float left = pickup.PickupSecondsRemaining;
                pickupText.color = left <= 10f ? DangerColor : WarnColor;
                pickupText.text = "PICK UP YOUR SLIPPER: " + Mathf.CeilToInt(left);
            }
        }

        // ---------------- Ten times a second ----------------

        private void RefreshPanels(GameManager gm, PlayerController local, ThrowingSystem throwing, PickupSystem pickup)
        {
            RefreshRole(local);
            RefreshRunnersLeft(gm);
            RefreshCanType(gm);
            RefreshTayaStatus();
            RefreshStatsAndHint(gm, local, throwing, pickup);
        }

        private void RefreshRole(PlayerController local)
        {
            if (roleText == null) return;

            if (local == null || local.Role.Value == PlayerRole.None)
            {
                roleText.text = "ROLE: -";
                if (rolePanel != null) rolePanel.color = NeutralPanelColor;
            }
            else if (local.Role.Value == PlayerRole.Taya)
            {
                roleText.text = "YOU ARE THE TAYA";
                if (rolePanel != null) rolePanel.color = TayaPanelColor;
            }
            else if (local.IsEliminated.Value)
            {
                roleText.text = "RUNNER - ELIMINATED";
                if (rolePanel != null) rolePanel.color = OutPanelColor;
            }
            else
            {
                roleText.text = "YOU ARE A RUNNER";
                if (rolePanel != null) rolePanel.color = RunnerPanelColor;
            }
        }

        private void RefreshRunnersLeft(GameManager gm)
        {
            if (runnersLeftText == null) return;
            int total = PlayerController.All.Count(p => p.Role.Value == PlayerRole.Runner);
            runnersLeftText.text = "RUNNERS LEFT: " + gm.AliveRunners.Value + " / " + total;
        }

        private void RefreshCanType(GameManager gm)
        {
            CanDefinition def = gm.Settings.GetCan(gm.Settings.RoundCanType);
            if (canSwatch != null) canSwatch.color = def.color;
            if (canText != null) canText.text = def.displayName.ToUpper() + "\n" + def.points + " POINTS PER HIT";
        }

        private static CanState? GetCanState()
        {
            ArenaLayout layout = ArenaLayout.Instance;
            if (layout == null) return null;
            foreach (CanController c in layout.Cans)
                if (c != null && c.IsSpawned && c.IsActiveTarget.Value) return c.State.Value;
            return null;
        }

        private static string CanStatusLabel(CanState? state)
        {
            if (state == CanState.Knocked) return "CAN DOWN - PUT IT BACK";
            if (state == CanState.Carried) return "CARRYING THE CAN BACK";
            return "CAN STANDING";
        }

        private static string TayaHint(CanState? state)
        {
            if (state == CanState.Knocked) return "The can was knocked down! Walk into it to pick it up, then carry it back to its spot.";
            if (state == CanState.Carried) return "Carry the can back to its spot. You cannot tag until it is standing again.";
            return "Touch a runner who just picked up their slipper and is still outside the line to eliminate them!";
        }

        private void RefreshTayaStatus()
        {
            if (tayaStatusText == null) return;

            PlayerController taya = PlayerController.All.FirstOrDefault(p => p.Role.Value == PlayerRole.Taya);
            if (taya == null)
            {
                tayaStatusText.text = "TAYA: -";
                tayaStatusText.color = SoftColor;
                return;
            }

            TayaController controller = taya.GetComponent<TayaController>();
            CanState? canState = GetCanState();
            bool armed = canState == null || canState == CanState.Standing; // true = the Taya is allowed to tag
            tayaStatusText.text = "TAYA: PLAYER " + taya.PlayerNumber.Value + "\n" + CanStatusLabel(canState) + "\nTAGS: " + taya.TagEliminations.Value;
            tayaStatusText.color = armed ? DangerColor : SoftColor;
        }

        private void RefreshStatsAndHint(GameManager gm, PlayerController local, ThrowingSystem throwing, PickupSystem pickup)
        {
            if (statsText == null || hintText == null) return;

            if (local == null || local.Role.Value == PlayerRole.None)
            {
                statsText.text = string.Empty;
                hintText.text = string.Empty;
                return;
            }

            string speed = "SPEED: " + local.MoveSpeed.Value.ToString("0.0");

            if (gm.Phase.Value == GamePhase.RoundEnded)
            {
                statsText.text = "ROUND OVER     POINTS: " + local.Points.Value + "     COINS: " + local.Coins.Value;
                hintText.text = string.Empty;
                return;
            }

            if (local.Role.Value == PlayerRole.Taya)
            {
                TayaController tayaController = local.GetComponent<TayaController>();
                CanState? canState = GetCanState();
                statsText.text = "ROLE: TAYA     " + speed + "     TAGS: " + local.TagEliminations.Value + "     COINS: " + local.Coins.Value;
                hintText.text = TayaHint(canState);
                return;
            }

            if (local.IsEliminated.Value)
            {
                statsText.text = "YOU ARE OUT     POINTS: " + local.Points.Value + "     COINS: " + local.Coins.Value;
                hintText.text = "You were eliminated. Watch the rest of the round.";
                return;
            }

            int window = Mathf.RoundToInt(gm.Settings.GetAimSeconds(gm.ElapsedSeconds));
            statsText.text = "POINTS: " + local.Points.Value + "     " + speed + "     AIM WINDOW: " + window + "s     COINS: " + local.Coins.Value;

            if (throwing != null && throwing.IsAiming.Value) hintText.text = "Aim with the MOUSE. Click or press SPACE to throw!";
            else if (throwing != null && throwing.HasSlipper.Value) hintText.text = "Walk onto the white line to start aiming.";
            else if (pickup != null && !pickup.HasLeftLine.Value) hintText.text = "Step OFF the white line first, then walk to your slipper!";
            else hintText.text = "Walk to your slipper to pick it up.";
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }
}
