using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TumbagPreso.Configuration;
using TumbagPreso.Multiplayer;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// Server-authoritative game flow. START GAME -> spin the can -> server picks the Taya at random -> roles are
    /// assigned and synchronized -> everyone loads the arena -> players are placed, the round can is activated,
    /// every runner receives a slipper and the round clock starts.
    /// Spawned dynamically by the server when the host starts, so it survives scene changes.
    /// </summary>
    public class GameManager : NetworkBehaviour
    {
        public const string ArenaSceneName = "GameArena";

        public static GameManager Instance { get; private set; }

        public NetworkVariable<GamePhase> Phase = new NetworkVariable<GamePhase>(GamePhase.Lobby);

        /// <summary>Player number (1-10) of the Taya, or 0 while nobody is selected.</summary>
        public NetworkVariable<int> TayaNumber = new NetworkVariable<int>(0);

        /// <summary>Server time at which the round started (used for the aiming time schedule).</summary>
        public NetworkVariable<double> RoundStartServerTime = new NetworkVariable<double>(0.0);

        /// <summary>Raised on every peer: message, seconds to show it.</summary>
        public event Action<string, float> Announcement;

        [SerializeField] private GameSettings settings;
        [SerializeField] private GameObject slipperPrefab;
        [SerializeField] private float revealSeconds = 3f;
        [SerializeField] private float spinTimeoutSeconds = 15f;

        private bool spinFinished;

        public GameSettings Settings
        {
            get
            {
                if (settings == null) settings = ScriptableObject.CreateInstance<GameSettings>();
                return settings;
            }
        }

        /// <summary>Seconds since the round started (0 outside of a round). Identical on every peer thanks to server time.</summary>
        public double ElapsedSeconds
        {
            get
            {
                if (!IsSpawned || Phase.Value != GamePhase.InRound) return 0.0;
                return Math.Max(0.0, NetworkManager.ServerTime.Time - RoundStartServerTime.Value);
            }
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer && NetworkManager.SceneManager != null)
                NetworkManager.SceneManager.OnLoadEventCompleted += OnSceneLoadCompleted;
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
            if (IsServer && NetworkManager != null && NetworkManager.SceneManager != null)
                NetworkManager.SceneManager.OnLoadEventCompleted -= OnSceneLoadCompleted;
        }

        /// <summary>Server only. Validates and starts the game flow. Called by LobbyManager when the host presses START GAME.</summary>
        public bool ServerBeginGame(out string error)
        {
            error = null;
            if (!IsServer)
            {
                error = "Only the host can start the game.";
                return false;
            }
            if (Phase.Value != GamePhase.Lobby)
            {
                error = "The game is already starting.";
                return false;
            }
            if (PlayerController.All.Count < LobbyManager.RequiredPlayers)
            {
                error = "Cannot start yet: " + PlayerController.All.Count + "/" + LobbyManager.RequiredPlayers + " players joined.";
                return false;
            }
            if (CanSpinner.Instance == null)
            {
                error = "The spinning can is missing from the lobby.";
                return false;
            }

            StartCoroutine(StartGameRoutine());
            return true;
        }

        private IEnumerator StartGameRoutine()
        {
            Phase.Value = GamePhase.SelectingTaya;
            TayaNumber.Value = 0;

            List<PlayerController> players = PlayerController.All.OrderBy(p => p.PlayerNumber.Value).ToList();
            foreach (PlayerController p in players) p.ServerSetRole(PlayerRole.None);

            // The server alone decides who is selected.
            PlayerController chosen = players[UnityEngine.Random.Range(0, players.Count)];
            CanSpinner spinner = CanSpinner.Instance;
            float targetAngle = spinner.AngleToward(chosen.transform.position);

            AnnounceRpc("SPINNING THE CAN...", 6f);
            spinFinished = false;
            spinner.SpinFinished += OnSpinFinished;
            spinner.ServerSpinTo(targetAngle);

            float deadline = Time.time + spinTimeoutSeconds;
            while (!spinFinished && Time.time < deadline) yield return null;
            spinner.SpinFinished -= OnSpinFinished;

            if (chosen == null || !chosen.IsSpawned || PlayerController.All.Count < LobbyManager.RequiredPlayers)
            {
                AbortToLobby("A player left. Start cancelled - press START GAME again.");
                yield break;
            }

            // Assign and synchronize roles: exactly one Taya, everyone else a Runner.
            foreach (PlayerController p in PlayerController.All)
                p.ServerSetRole(p == chosen ? PlayerRole.Taya : PlayerRole.Runner);

            TayaNumber.Value = chosen.PlayerNumber.Value;
            Phase.Value = GamePhase.TayaSelected;
            AnnounceRpc("PLAYER " + chosen.PlayerNumber.Value + " IS THE TAYA!", revealSeconds + 1f);

            yield return new WaitForSeconds(revealSeconds);

            if (PlayerController.All.Count < LobbyManager.RequiredPlayers)
            {
                AbortToLobby("A player left. Start cancelled - press START GAME again.");
                yield break;
            }

            Phase.Value = GamePhase.LoadingArena;
            SceneEventProgressStatus status = NetworkManager.SceneManager.LoadScene(ArenaSceneName, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
                AbortToLobby("Could not load the arena (" + status + ").");
        }

        private void OnSpinFinished()
        {
            spinFinished = true;
        }

        private void AbortToLobby(string reason)
        {
            foreach (PlayerController p in PlayerController.All) p.ServerSetRole(PlayerRole.None);
            TayaNumber.Value = 0;
            Phase.Value = GamePhase.Lobby;
            AnnounceRpc(reason, 4f);
        }

        // ---------------- Arena setup ----------------

        private void OnSceneLoadCompleted(string sceneName, LoadSceneMode mode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
        {
            if (sceneName != ArenaSceneName || Phase.Value != GamePhase.LoadingArena) return;
            PlacePlayers();
            BeginRound();
        }

        /// <summary>Moves the Taya to the Taya spawn and the runners (by player number) to the runner spawn points.</summary>
        private void PlacePlayers()
        {
            ArenaLayout layout = ArenaLayout.Instance;
            if (layout == null)
            {
                Debug.LogError("[GameManager] ArenaLayout not found in the arena scene - cannot place players.");
                return;
            }

            PlayerController taya = PlayerController.All.FirstOrDefault(p => p.Role.Value == PlayerRole.Taya);
            if (taya != null) taya.ServerTeleport(layout.TayaSpawn);

            List<PlayerController> runners = PlayerController.All
                .Where(p => p.Role.Value == PlayerRole.Runner)
                .OrderBy(p => p.PlayerNumber.Value)
                .ToList();
            for (int i = 0; i < runners.Count; i++)
                runners[i].ServerTeleport(layout.GetRunnerSpawn(i));

            foreach (PlayerController p in PlayerController.All) p.SetMovementLocked(false);
        }

        /// <summary>Resets stats, activates the round's can, gives every runner a slipper and starts the round clock.</summary>
        private void BeginRound()
        {
            foreach (PlayerController p in PlayerController.All) p.ServerResetStats();

            ActivateRoundCan();
            SpawnSlippers();

            RoundStartServerTime.Value = NetworkManager.ServerTime.Time;
            Phase.Value = GamePhase.InRound;
        }

        /// <summary>Only the can of the configured type is active (visible and hittable); it is placed at the can spawn point.</summary>
        private void ActivateRoundCan()
        {
            ArenaLayout layout = ArenaLayout.Instance;
            if (layout == null) return;

            CanType type = Settings.RoundCanType;
            bool found = layout.Cans.Any(c => c != null && c.ConfiguredType == type);
            if (!found) type = layout.Cans[0].ConfiguredType;

            foreach (CanController can in layout.Cans)
            {
                if (can == null) continue;
                bool active = can.ConfiguredType == type;
                can.ServerSetActiveTarget(active);
                if (active) can.ServerMoveTo(layout.CanSpawn);
            }
        }

        private void SpawnSlippers()
        {
            if (slipperPrefab == null)
            {
                Debug.LogError("[GameManager] Slipper prefab is not assigned - runners will have no slipper.");
                return;
            }

            foreach (PlayerController runner in PlayerController.All.Where(p => p.Role.Value == PlayerRole.Runner))
            {
                ThrowingSystem throwing = runner.GetComponent<ThrowingSystem>();
                if (throwing == null) continue;

                GameObject go = Instantiate(slipperPrefab, runner.transform.position, Quaternion.identity);
                go.GetComponent<NetworkObject>().Spawn(true);
                throwing.ServerGiveSlipper(go.GetComponent<SlipperController>());
            }
        }

        // ---------------- Announcements ----------------

        /// <summary>Server only. Shows a banner message on every peer.</summary>
        public void ServerAnnounce(string message, float seconds)
        {
            if (IsServer) AnnounceRpc(message, seconds);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void AnnounceRpc(string message, float seconds)
        {
            Announcement?.Invoke(message, seconds);
        }
    }
}
