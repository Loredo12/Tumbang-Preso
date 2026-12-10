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
        public const string LobbySceneName = "Lobby";

        public static GameManager Instance { get; private set; }

        public NetworkVariable<GamePhase> Phase = new NetworkVariable<GamePhase>(GamePhase.Lobby);

        /// <summary>Player number (1-10) of the Taya, or 0 while nobody is selected.</summary>
        public NetworkVariable<int> TayaNumber = new NetworkVariable<int>(0);

        /// <summary>Server time at which the round started (used for the aiming time schedule).</summary>
        public NetworkVariable<double> RoundStartServerTime = new NetworkVariable<double>(0.0);

        /// <summary>Runners still in the round (not eliminated). Phase 7 ends the round when this reaches 0.</summary>
        public NetworkVariable<int> AliveRunners = new NetworkVariable<int>(0);

        /// <summary>Elapsed round time when the round ended (frozen so every peer shows the same final time).</summary>
        public NetworkVariable<double> RoundFinalElapsed = new NetworkVariable<double>(0.0);

        /// <summary>Who won the round. None until the round ends.</summary>
        public NetworkVariable<RoundWinner> Winner = new NetworkVariable<RoundWinner>(RoundWinner.None);

        /// <summary>Why the round ended.</summary>
        public NetworkVariable<RoundEndReason> EndReason = new NetworkVariable<RoundEndReason>(RoundEndReason.None);

        /// <summary>Raised on every peer: message, seconds to show it.</summary>
        public event Action<string, float> Announcement;

        [SerializeField] private GameSettings settings;
        [SerializeField] private GameObject slipperPrefab;
        [SerializeField] private float revealSeconds = 3f;
        [SerializeField] private float spinTimeoutSeconds = 15f;

        private bool spinFinished;
        private bool rewardsGranted;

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
                if (!IsSpawned) return 0.0;
                if (Phase.Value == GamePhase.RoundEnded) return RoundFinalElapsed.Value;
                if (Phase.Value != GamePhase.InRound) return 0.0;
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

        // ---------------- Play again / return to lobby ----------------

        private bool autoStartAfterLobby;

        /// <summary>Server only (host). PLAY AGAIN: everyone returns to the lobby circle and the can spins again for a new Taya. Coins are kept.</summary>
        public bool ServerPlayAgain(out string error)
        {
            if (!CanLeaveFinishedRound(out error)) return false;
            if (PlayerController.All.Count < LobbyManager.RequiredPlayers)
            {
                error = "Cannot play again: " + PlayerController.All.Count + "/" + LobbyManager.RequiredPlayers + " players are left. Use RETURN TO LOBBY and wait for more players.";
                return false;
            }
            return BeginReturnToLobby(true, out error);
        }

        /// <summary>Server only (host). RETURN TO LOBBY: everyone goes back to the lobby circle and waits for START GAME. Coins are kept.</summary>
        public bool ServerReturnToLobby(out string error)
        {
            if (!CanLeaveFinishedRound(out error)) return false;
            return BeginReturnToLobby(false, out error);
        }

        private bool CanLeaveFinishedRound(out string error)
        {
            error = null;
            if (!IsServer)
            {
                error = "Only the host can choose.";
                return false;
            }
            if (Phase.Value != GamePhase.RoundEnded)
            {
                error = "The round is not over yet.";
                return false;
            }
            return true;
        }

        private bool BeginReturnToLobby(bool autoStart, out string error)
        {
            error = null;
            autoStartAfterLobby = autoStart;
            Phase.Value = GamePhase.ReturningToLobby;
            SceneEventProgressStatus status = NetworkManager.SceneManager.LoadScene(LobbySceneName, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                Phase.Value = GamePhase.RoundEnded;
                error = "Could not load the lobby (" + status + ").";
                return false;
            }
            return true;
        }

        /// <summary>The lobby scene is loaded on every peer: put everybody back on their lobby slot, reset the game state and, for PLAY AGAIN, spin the can again.</summary>
        private IEnumerator FinishReturnToLobby()
        {
            foreach (PlayerController p in PlayerController.All.ToList())
            {
                int slot = Mathf.Max(0, p.PlayerNumber.Value - 1);
                p.ServerResetForLobby(NetworkManagerSetup.Instance.GetSpawnPosition(slot));
            }

            TayaNumber.Value = 0;
            AliveRunners.Value = 0;
            RoundFinalElapsed.Value = 0.0;
            RoundStartServerTime.Value = 0.0;
            Winner.Value = RoundWinner.None;
            EndReason.Value = RoundEndReason.None;
            rewardsGranted = false;
            Phase.Value = GamePhase.Lobby;

            bool autoStart = autoStartAfterLobby;
            autoStartAfterLobby = false;

            if (!autoStart)
            {
                AnnounceRpc("BACK IN THE LOBBY - the host can press START GAME", 4f);
                yield break;
            }

            AnnounceRpc("NEW GAME STARTING...", 2f);
            yield return new WaitForSeconds(2f);

            if (Phase.Value != GamePhase.Lobby) yield break; // the host already pressed START GAME

            string error;
            if (!ServerBeginGame(out error)) AnnounceRpc(error, 4f);
        }

        // ---------------- Arena setup ----------------

        private void OnSceneLoadCompleted(string sceneName, LoadSceneMode mode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
        {
            if (sceneName == LobbySceneName && Phase.Value == GamePhase.ReturningToLobby)
            {
                StartCoroutine(FinishReturnToLobby());
                return;
            }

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

            foreach (PlayerController p in PlayerController.All)
                p.SetMovementLocked(p.Role.Value == PlayerRole.Taya && Settings.TayaStartDelaySeconds > 0f);
        }

        /// <summary>Server only. Gives the runners a head start: the Taya is released a few seconds after the round begins.</summary>
        private IEnumerator ReleaseTayaAfterDelay(float seconds)
        {
            AnnounceRpc("TAYA IS FROZEN FOR " + Mathf.CeilToInt(seconds) + " SECONDS - RUNNERS, SPREAD OUT!", Mathf.Min(seconds, 4f));
            yield return new WaitForSeconds(seconds);
            if (Phase.Value != GamePhase.InRound) yield break;
            foreach (PlayerController p in PlayerController.All)
                if (p.Role.Value == PlayerRole.Taya) p.SetMovementLocked(false);
            AnnounceRpc("THE TAYA IS FREE!", 2f);
        }

        /// <summary>Resets stats, activates the round's can, gives every runner a slipper and starts the round clock.</summary>
        private void BeginRound()
        {
            foreach (PlayerController p in PlayerController.All) p.ServerResetStats();

            ActivateRoundCan();
            SpawnSlippers();

            Winner.Value = RoundWinner.None;
            rewardsGranted = false;
            EndReason.Value = RoundEndReason.None;
            RoundFinalElapsed.Value = 0.0;
            AliveRunners.Value = PlayerController.All.Count(p => p.Role.Value == PlayerRole.Runner);
            RoundStartServerTime.Value = NetworkManager.ServerTime.Time;
            Phase.Value = GamePhase.InRound;

            if (Settings.TayaStartDelaySeconds > 0f) StartCoroutine(ReleaseTayaAfterDelay(Settings.TayaStartDelaySeconds));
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
                can.ServerResetState();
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

        // ---------------- Round timer and win conditions ----------------

        /// <summary>Seconds left in the round (frozen once the round has ended).</summary>
        public double RemainingSeconds
        {
            get { return Math.Max(0.0, Settings.RoundSeconds - ElapsedSeconds); }
        }

        /// <summary>Formats seconds as MM:SS (rounded up, so a fresh 10 minute round shows 10:00).</summary>
        public static string FormatClock(double seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt((float)seconds));
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || Phase.Value != GamePhase.InRound) return;

            // Keep the runner count right even when a runner disconnects.
            int alive = PlayerController.All.Count(p => p.Role.Value == PlayerRole.Runner && !p.IsEliminated.Value);
            if (alive != AliveRunners.Value) AliveRunners.Value = alive;

            // The Taya quit or disconnected: the runners win.
            if (!PlayerController.All.Any(p => p.Role.Value == PlayerRole.Taya))
            {
                ServerEndRound(RoundWinner.Runners, RoundEndReason.TayaLeft);
                return;
            }

            // Every runner is eliminated (or gone): the Taya wins.
            if (alive == 0)
            {
                ServerEndRound(RoundWinner.Taya, RoundEndReason.AllRunnersEliminated);
                return;
            }

            // The timer ran out while at least one runner is alive: the runners win.
            if (ElapsedSeconds >= Settings.RoundSeconds)
                ServerEndRound(RoundWinner.Runners, RoundEndReason.TimeUp);
        }

        /// <summary>
        /// Server only. Ends the round. A round can end only once: the first call wins and every later call is ignored.
        /// Gameplay stops: nobody can move, aim, throw, be eliminated or score any more.
        /// </summary>
        public void ServerEndRound(RoundWinner winner, RoundEndReason reason)
        {
            if (!IsServer || Phase.Value != GamePhase.InRound) return;

            RoundFinalElapsed.Value = Math.Min(ElapsedSeconds, Settings.RoundSeconds); // read before the phase changes
            Phase.Value = GamePhase.RoundEnded;
            Winner.Value = winner;
            EndReason.Value = reason;
            ServerGrantRewards(winner);

            foreach (PlayerController p in PlayerController.All) p.SetMovementLocked(true);
            foreach (SlipperController s in SlipperController.All) s.ServerFreeze();

            string message;
            switch (reason)
            {
                case RoundEndReason.TimeUp: message = "TIME IS UP - RUNNERS WIN!"; break;
                case RoundEndReason.AllRunnersEliminated: message = "ALL RUNNERS ARE OUT - TAYA WINS!"; break;
                case RoundEndReason.TayaLeft: message = "THE TAYA LEFT - RUNNERS WIN!"; break;
                default: message = winner + " WIN!"; break;
            }
            AnnounceRpc(message, 12f);
        }

        // ---------------- Rewards ----------------

        /// <summary>
        /// Server only. Called once when the round ends: pays every runner and the Taya. Guarded twice (here and per player),
        /// so a reward can never be paid twice for the same round.
        /// </summary>
        private void ServerGrantRewards(RoundWinner winner)
        {
            if (!IsServer || rewardsGranted) return;
            rewardsGranted = true;

            foreach (PlayerController p in PlayerController.All.ToList())
            {
                int coins;
                if (p.Role.Value == PlayerRole.Runner)
                    coins = Settings.CalculateRunnerCoins(p.Points.Value, !p.IsEliminated.Value, winner == RoundWinner.Runners);
                else if (p.Role.Value == PlayerRole.Taya)
                    coins = Settings.CalculateTayaCoins(p.TagEliminations.Value, p.TimeoutEliminations.Value, winner == RoundWinner.Taya);
                else continue;

                p.ServerGrantRoundReward(coins);
            }
        }

        // ---------------- Eliminations ----------------

        /// <summary>Server only. Updates the runner count and tells everyone who is out and why.</summary>
        public void ServerOnRunnerEliminated(PlayerController runner, EliminationReason reason)
        {
            if (!IsServer) return;

            int alive = PlayerController.All.Count(p => p.Role.Value == PlayerRole.Runner && !p.IsEliminated.Value);
            AliveRunners.Value = alive;

            string how = reason == EliminationReason.Tagged ? "TAGGED BY THE TAYA" : "SLIPPER NOT PICKED UP IN TIME";
            AnnounceRpc("PLAYER " + runner.PlayerNumber.Value + " IS OUT! (" + how + ")  " + alive + " RUNNERS LEFT", 3.5f);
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
