using System.Collections.Generic;
using TumbagPreso.Gameplay;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace TumbagPreso.Multiplayer
{
    /// <summary>
    /// Configures connection approval (max 10 players), assigns lobby slots and spawn positions,
    /// and exposes simple session control (host / join / leave) for the UI.
    /// Also owns a temporary IMGUI test panel (used only by the Phase 1 test scene).
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    [RequireComponent(typeof(UnityTransport))]
    public class NetworkManagerSetup : MonoBehaviour
    {
        public const int MaxPlayers = 10;

        /// <summary>Players needed before START GAME unlocks. 10 by default; lower it only for solo testing.</summary>
        public static int RequiredPlayers
        {
            get { return Instance != null ? Mathf.Clamp(Instance.requiredPlayers, 1, MaxPlayers) : MaxPlayers; }
        }
        public static NetworkManagerSetup Instance { get; private set; }

        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [SerializeField] private float spawnRadius = 4f;
        [SerializeField] private bool showDebugPanel = true;
        [SerializeField] private GameObject gameManagerPrefab;

        [Header("Testing (leave at 10 for the real game)")]
        [SerializeField, Range(1, 10)] private int requiredPlayers = 10;

        private NetworkManager networkManager;
        private UnityTransport transport;
        private readonly Dictionary<ulong, int> slotByClient = new Dictionary<ulong, int>();
        private string status = "Offline";
        private bool panelConnected;

        public string Status => status;

        public string Address
        {
            get => address;
            set => address = string.IsNullOrWhiteSpace(value) ? "127.0.0.1" : value.Trim();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("Duplicate NetworkManagerSetup found - destroying the extra NetworkManager object.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            networkManager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            // A crashed or killed client is noticed after this time (the default is 30 s, which leaves a ghost player in the lobby).
            transport.DisconnectTimeoutMS = 6000;

            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.ConnectionApprovalCallback = ApproveConnection;
            networkManager.OnClientConnectedCallback += OnClientConnected;
            networkManager.OnClientDisconnectCallback += OnClientDisconnected;
            networkManager.OnServerStopped += OnServerStopped;
            networkManager.OnServerStarted += OnServerStarted;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (networkManager == null) return;
            networkManager.OnClientConnectedCallback -= OnClientConnected;
            networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            networkManager.OnServerStopped -= OnServerStopped;
            networkManager.OnServerStarted -= OnServerStarted;
        }

        // ---------------- Server-side slot / approval logic ----------------

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            ulong clientId = request.ClientNetworkId;
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null && gameManager.Phase.Value != GamePhase.Lobby && !slotByClient.ContainsKey(clientId))
            {
                response.Approved = false;
                response.CreatePlayerObject = false;
                response.Reason = "Game already in progress.";
                return;
            }

            int slot = GetOrAssignSlot(clientId);

            if (slot < 0)
            {
                response.Approved = false;
                response.CreatePlayerObject = false;
                response.Reason = "Lobby is full (" + MaxPlayers + "/" + MaxPlayers + ").";
                return;
            }

            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Position = GetSpawnPosition(slot);
            response.Rotation = Quaternion.identity;
            response.Pending = false;
        }

        /// <summary>Server only. Returns the 0-based lobby slot for a client, assigning one if needed. -1 if the lobby is full.</summary>
        public int GetOrAssignSlot(ulong clientId)
        {
            if (slotByClient.TryGetValue(clientId, out int existing)) return existing;

            for (int slot = 0; slot < MaxPlayers; slot++)
            {
                if (!slotByClient.ContainsValue(slot))
                {
                    slotByClient[clientId] = slot;
                    return slot;
                }
            }
            return -1;
        }

        /// <summary>Position of a lobby slot on the circle (slot 0 is at the top, going counter-clockwise).</summary>
        public static Vector2 GetSlotPosition(int slot, float radius)
        {
            float angle = (slot / (float)MaxPlayers) * Mathf.PI * 2f + Mathf.PI * 0.5f;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        public Vector2 GetSpawnPosition(int slot)
        {
            return GetSlotPosition(slot, spawnRadius);
        }

        // ---------------- Callbacks ----------------

        private void OnClientConnected(ulong clientId)
        {
            if (!networkManager.IsServer && clientId == networkManager.LocalClientId)
                status = "Connected to host";
            Debug.Log("[Network] Client connected: " + clientId);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            Debug.Log("[Network] Client disconnected: " + clientId);
            if (networkManager.IsServer)
            {
                slotByClient.Remove(clientId);
            }
            else
            {
                string reason = networkManager.DisconnectReason;
                status = string.IsNullOrEmpty(reason) ? "Disconnected" : "Disconnected: " + reason;
            }
        }

        private void OnServerStarted()
        {
            // The GameManager is a network object spawned by the server so it survives scene changes.
            if (gameManagerPrefab == null || GameManager.Instance != null) return;
            GameObject go = Instantiate(gameManagerPrefab);
            go.GetComponent<NetworkObject>().Spawn(false);
        }

        private void OnServerStopped(bool wasHost)
        {
            slotByClient.Clear();
            status = "Offline";
        }

        // ---------------- Session control ----------------

        public void StartHostSession()
        {
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            status = networkManager.StartHost() ? "Hosting on port " + port : "Failed to start host";
        }

        public void StartClientSession()
        {
            transport.SetConnectionData(address, port);
            status = "Connecting to " + address + ":" + port + "...";
            if (!networkManager.StartClient()) status = "Failed to start client";
        }

        public void Disconnect()
        {
            networkManager.Shutdown();
            status = "Offline";
        }

        // ---------------- Temporary Phase 1 test panel ----------------

        private void OnGUI()
        {
            if (!showDebugPanel || networkManager == null) return;

            // The control layout must be identical in the Layout and Repaint events of one frame, otherwise IMGUI logs
            // "EndLayoutGroup: BeginLayoutGroup must be called first". Decide it once, on the Layout event.
            if (Event.current.type == EventType.Layout) panelConnected = networkManager.IsClient || networkManager.IsServer;

            float s = Mathf.Max(1f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUILayout.BeginArea(new Rect(10, 10, 300, 260), GUI.skin.box);
            GUILayout.Label("TUMBAG PRESO - Network Test (Phase 1)");
            GUILayout.Label("Status: " + status);

            if (!panelConnected)
            {
                GUILayout.Label("Host address (for Client):");
                address = GUILayout.TextField(address);
                if (GUILayout.Button("Start Host")) StartHostSession();
                if (GUILayout.Button("Start Client")) StartClientSession();
            }
            else
            {
                GUILayout.Label("Players: " + PlayerController.All.Count + "/" + MaxPlayers);
                GUILayout.Label("Move: WASD / Arrow keys");
                if (GUILayout.Button("Disconnect")) Disconnect();
            }
            GUILayout.EndArea();
        }
    }
}
