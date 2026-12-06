using TMPro;
using TumbagPreso.Gameplay;
using TumbagPreso.Multiplayer;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace TumbagPreso.UI
{
    /// <summary>
    /// Lobby screen: connection panel, X/10 counter, player list, START GAME button and status text.
    /// All lobby data is read from synchronized objects, so every peer shows the same information.
    /// </summary>
    public class LobbyUI : MonoBehaviour
    {
        [Header("Connection")]
        [SerializeField] private GameObject connectionPanel;
        [SerializeField] private TMP_InputField addressInput;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;

        [Header("Lobby")]
        [SerializeField] private TMP_Text countText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private TMP_Text notificationText;
        [SerializeField] private Button startButton;
        [SerializeField] private Button leaveButton;
        [SerializeField] private Image[] rowSwatches;
        [SerializeField] private TMP_Text[] rowTexts;

        private static readonly Color EmptySwatch = new Color(0.30f, 0.32f, 0.38f, 1f);
        private static readonly Color EmptyText = new Color(0.55f, 0.58f, 0.65f, 1f);

        private LobbyManager subscribedLobby;
        private float hideNotificationAt;
        private float nextRefresh;

        private void Awake()
        {
            hostButton.onClick.AddListener(OnHostClicked);
            joinButton.onClick.AddListener(OnJoinClicked);
            startButton.onClick.AddListener(OnStartClicked);
            leaveButton.onClick.AddListener(OnLeaveClicked);
            notificationText.text = string.Empty;
        }

        private void OnDestroy()
        {
            if (subscribedLobby != null) subscribedLobby.NotificationReceived -= ShowNotification;
        }

        private void Update()
        {
            TrackLobbyManager();

            if (notificationText.text.Length > 0 && Time.unscaledTime > hideNotificationAt)
                notificationText.text = string.Empty;

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            Refresh();
        }

        private void TrackLobbyManager()
        {
            LobbyManager current = LobbyManager.Instance;
            if (current == subscribedLobby) return;

            if (subscribedLobby != null) subscribedLobby.NotificationReceived -= ShowNotification;
            subscribedLobby = current;
            if (subscribedLobby != null) subscribedLobby.NotificationReceived += ShowNotification;
        }

        private void Refresh()
        {
            NetworkManagerSetup setup = NetworkManagerSetup.Instance;
            NetworkManager nm = NetworkManager.Singleton;
            if (setup == null || nm == null) return;

            bool online = nm.IsClient || nm.IsServer;
            bool isHost = nm.IsServer;
            bool connecting = nm.IsClient && !nm.IsServer && !nm.IsConnectedClient;
            int required = LobbyManager.RequiredPlayers;
            int count = PlayerController.All.Count;
            bool full = count >= required;
            bool inLobbyPhase = GameManager.Instance == null || GameManager.Instance.Phase.Value == GamePhase.Lobby;

            connectionPanel.SetActive(!online);
            leaveButton.gameObject.SetActive(online);
            startButton.gameObject.SetActive(isHost);
            startButton.interactable = isHost && full && inLobbyPhase;

            statusText.text = "Status: " + setup.Status;
            countText.text = "Connected: " + count + "/" + required;

            if (!online) hintText.text = "Host a game, or enter the host address and join.";
            else if (connecting) hintText.text = "Connecting...";
            else if (!inLobbyPhase) hintText.text = "Spinning the can... who will be the Taya?";
            else if (!full) hintText.text = "Waiting for players... (" + count + "/" + required + ")";
            else if (isHost) hintText.text = "All " + required + " players are here! Press START GAME.";
            else hintText.text = "Waiting for the host to start the game...";

            RefreshRows();
        }

        private void RefreshRows()
        {
            int rows = rowTexts.Length;
            PlayerController[] bySlot = new PlayerController[rows];
            foreach (PlayerController p in PlayerController.All)
            {
                int n = p.PlayerNumber.Value;
                if (n >= 1 && n <= rows) bySlot[n - 1] = p;
            }

            for (int i = 0; i < rows; i++)
            {
                PlayerController p = bySlot[i];
                if (p != null)
                {
                    string label = "Player " + (i + 1);
                    if (p.NetworkObject.IsPlayerObject && p.OwnerClientId == NetworkManager.ServerClientId) label += "  [HOST]";
                    if (p.IsLocalPlayer) label += "  [YOU]";
                    rowTexts[i].text = label;
                    rowTexts[i].color = Color.white;
                    rowSwatches[i].color = PlayerController.GetColor(i + 1);
                }
                else
                {
                    rowTexts[i].text = "Slot " + (i + 1) + "  (empty)";
                    rowTexts[i].color = EmptyText;
                    rowSwatches[i].color = EmptySwatch;
                }
            }
        }

        private void ShowNotification(string message)
        {
            notificationText.text = message;
            hideNotificationAt = Time.unscaledTime + 5f;
        }

        // ---------------- Button handlers ----------------

        private void OnHostClicked()
        {
            NetworkManagerSetup.Instance.StartHostSession();
        }

        private void OnJoinClicked()
        {
            NetworkManagerSetup.Instance.Address = addressInput.text;
            NetworkManagerSetup.Instance.StartClientSession();
        }

        private void OnStartClicked()
        {
            LobbyManager lobby = LobbyManager.Instance;
            if (lobby == null)
            {
                ShowNotification("The lobby is not ready yet.");
                return;
            }

            if (!lobby.TryStartGame(out string error)) ShowNotification(error);
        }

        private void OnLeaveClicked()
        {
            NetworkManagerSetup.Instance.Disconnect();
        }
    }
}
