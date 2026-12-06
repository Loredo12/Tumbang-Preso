using System.Linq;
using TMPro;
using TumbagPreso.Gameplay;
using UnityEngine;

namespace TumbagPreso.UI
{
    /// <summary>
    /// Minimal in-game HUD for the local player: points, speed, current aiming window, live aiming countdown and a hint.
    /// (Phase 9 builds the complete game UI.)
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text statsText;
        [SerializeField] private TMP_Text aimText;
        [SerializeField] private TMP_Text hintText;

        private float nextRefresh;

        private void Update()
        {
            // The aiming countdown is shown every frame; the rest 10 times a second.
            PlayerController local = PlayerController.All.FirstOrDefault(p => p.IsLocalPlayer);
            ThrowingSystem throwing = local != null ? local.GetComponent<ThrowingSystem>() : null;

            if (throwing != null && throwing.IsAiming.Value)
                aimText.text = "AIM TIME: " + throwing.AimSecondsRemaining.ToString("0.0");
            else if (aimText.text.Length > 0)
                aimText.text = string.Empty;

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            RefreshTexts(local, throwing);
        }

        private void RefreshTexts(PlayerController local, ThrowingSystem throwing)
        {
            GameManager gm = GameManager.Instance;
            if (local == null || gm == null || local.Role.Value == PlayerRole.None)
            {
                statsText.text = string.Empty;
                hintText.text = string.Empty;
                return;
            }

            string speed = "SPEED: " + local.MoveSpeed.Value.ToString("0.0");
            if (local.Role.Value == PlayerRole.Taya)
            {
                statsText.text = "ROLE: TAYA     " + speed;
                hintText.text = "You are the TAYA. Guard the can!";
                return;
            }

            int window = Mathf.RoundToInt(gm.Settings.GetAimSeconds(gm.ElapsedSeconds));
            statsText.text = "POINTS: " + local.Points.Value + "     " + speed + "     AIM WINDOW: " + window + "s";

            if (gm.Phase.Value != GamePhase.InRound) hintText.text = string.Empty;
            else if (throwing != null && throwing.IsAiming.Value) hintText.text = "Aim with the MOUSE. Click or press SPACE to throw!";
            else if (throwing != null && throwing.HasSlipper.Value) hintText.text = "Walk onto the white line to start aiming.";
            else hintText.text = "Your slipper is coming back (test mode).";
        }
    }
}
