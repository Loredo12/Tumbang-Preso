using System;
using System.Linq;
using TMPro;
using TumbagPreso.Gameplay;
using TumbagPreso.Multiplayer;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace TumbagPreso.UI
{
    [Serializable]
    public class ResultRow
    {
        public GameObject root;
        public Image swatch;
        public TMP_Text nameText;
        public TMP_Text roleText;
        public TMP_Text pointsText;
        public TMP_Text earnedText;
        public TMP_Text totalText;
    }

    /// <summary>
    /// End-of-round results screen: the winning side, the local result, every player's points and coins, and the
    /// PLAY AGAIN / RETURN TO LOBBY buttons. Only the host (the server) can choose what happens next.
    /// </summary>
    public class ResultsUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text personalText;
        [SerializeField] private TMP_Text reasonText;
        [SerializeField] private TMP_Text summaryText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private ResultRow[] rows;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private Button returnButton;
        [SerializeField] private float showDelaySeconds = 1.5f;

        private static readonly Color WinColor = new Color(0.4f, 1f, 0.5f);
        private static readonly Color DangerColor = new Color(1f, 0.3f, 0.3f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        private static readonly Color Dim = new Color(0.55f, 0.58f, 0.65f);

        private float endedSince = -1f;
        private float nextRefresh;
        private string notice = string.Empty;
        private float noticeUntil;

        private void Awake()
        {
            playAgainButton.onClick.AddListener(OnPlayAgainClicked);
            returnButton.onClick.AddListener(OnReturnClicked);
            panel.SetActive(false);
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            bool ended = gm != null && gm.Phase.Value == GamePhase.RoundEnded;
            if (!ended)
            {
                if (panel.activeSelf) panel.SetActive(false);
                endedSince = -1f;
                return;
            }

            if (endedSince < 0f) endedSince = Time.unscaledTime;
            if (Time.unscaledTime - endedSince < showDelaySeconds) return;

            if (!panel.activeSelf)
            {
                panel.SetActive(true);
                nextRefresh = 0f;
            }

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.2f;
            Refresh(gm);
        }

        private void Refresh(GameManager gm)
        {
            PlayerController local = PlayerController.All.FirstOrDefault(p => p.IsLocalPlayer);
            bool runnersWon = gm.Winner.Value == RoundWinner.Runners;

            titleText.text = runnersWon ? "RUNNERS WIN!" : "TAYA WINS!";
            titleText.color = runnersWon ? WinColor : DangerColor;
            reasonText.text = ReasonOf(gm.EndReason.Value) + "     ROUND TIME " + GameManager.FormatClock(gm.RoundFinalElapsed.Value);

            if (local != null && local.Role.Value != PlayerRole.None)
            {
                bool won = (runnersWon && local.Role.Value == PlayerRole.Runner) || (!runnersWon && local.Role.Value == PlayerRole.Taya);
                personalText.text = won ? "YOU WIN!" : "YOU LOSE!";
                personalText.color = won ? WinColor : DangerColor;

                string first = local.Role.Value == PlayerRole.Taya ? "TAGS: " + local.TagEliminations.Value : "POINTS: " + local.Points.Value;
                summaryText.text = first + "     COINS EARNED: +" + local.LastRoundCoins.Value + "     TOTAL COINS: " + local.Coins.Value;
            }
            else
            {
                personalText.text = string.Empty;
                summaryText.text = string.Empty;
            }

            RefreshRows();
            RefreshButtons();
        }

        private void RefreshRows()
        {
            var ordered = PlayerController.All
                .Where(p => p.PlayerNumber.Value > 0)
                .OrderByDescending(p => p.LastRoundCoins.Value)
                .ThenBy(p => p.PlayerNumber.Value)
                .ToList();

            for (int i = 0; i < rows.Length; i++)
            {
                ResultRow row = rows[i];
                if (i >= ordered.Count)
                {
                    row.root.SetActive(false);
                    continue;
                }

                PlayerController p = ordered[i];
                int number = p.PlayerNumber.Value;
                bool taya = p.Role.Value == PlayerRole.Taya;
                bool isOut = p.IsEliminated.Value;

                string label = "Player " + number;
                if (p.IsLocalPlayer) label += " (YOU)";

                row.root.SetActive(true);
                row.swatch.color = taya ? PlayerController.TayaColor : PlayerController.GetColor(number);
                row.nameText.text = label;
                row.nameText.color = p.IsLocalPlayer ? Gold : Color.white;
                row.roleText.text = taya ? "TAYA" : (isOut ? "OUT" : "SURVIVED");
                row.roleText.color = taya ? DangerColor : (isOut ? Dim : WinColor);
                row.pointsText.text = taya ? p.TagEliminations.Value + " TAGS" : p.Points.Value.ToString();
                row.earnedText.text = "+" + p.LastRoundCoins.Value;
                row.totalText.text = p.Coins.Value.ToString();
            }
        }

        private void RefreshButtons()
        {
            NetworkManager nm = NetworkManager.Singleton;
            bool isHost = nm != null && nm.IsServer;
            int count = PlayerController.All.Count;
            int required = LobbyManager.RequiredPlayers;
            bool enough = count >= required;

            playAgainButton.interactable = isHost && enough;
            returnButton.interactable = isHost;

            if (Time.unscaledTime < noticeUntil) messageText.text = notice;
            else if (!isHost) messageText.text = "Waiting for the host to choose...";
            else if (!enough) messageText.text = "PLAY AGAIN needs " + required + " players (" + count + "/" + required + "). Use RETURN TO LOBBY.";
            else messageText.text = "Choose what to do next.";
        }

        private static string ReasonOf(RoundEndReason reason)
        {
            switch (reason)
            {
                case RoundEndReason.TimeUp: return "TIME IS UP";
                case RoundEndReason.AllRunnersEliminated: return "ALL RUNNERS WERE ELIMINATED";
                case RoundEndReason.TayaLeft: return "THE TAYA LEFT THE GAME";
                default: return "ROUND OVER";
            }
        }

        // ---------------- Button handlers ----------------

        private void OnPlayAgainClicked()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            string error;
            if (!gm.ServerPlayAgain(out error)) ShowNotice(error);
        }

        private void OnReturnClicked()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            string error;
            if (!gm.ServerReturnToLobby(out error)) ShowNotice(error);
        }

        private void ShowNotice(string message)
        {
            notice = message;
            noticeUntil = Time.unscaledTime + 5f;
        }
    }
}
