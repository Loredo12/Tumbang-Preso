using System;
using TumbagPreso.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace TumbagPreso.Multiplayer
{
    /// <summary>
    /// Scene-placed network object for the lobby. The server freezes lobby players in their circle slots
    /// and validates START GAME (host only, exactly 10 players) before handing over to the GameManager.
    /// Player count / list are derived from the synchronized player objects, so every peer sees the same data.
    /// </summary>
    public class LobbyManager : NetworkBehaviour
    {
        public static LobbyManager Instance { get; private set; }
        public static int RequiredPlayers { get { return NetworkManagerSetup.RequiredPlayers; } }

        /// <summary>Raised on every peer when the server sends a lobby notification.</summary>
        public event Action<string> NotificationReceived;

        /// <summary>Server only. Raised after START GAME has been validated and the game flow has begun.</summary>
        public event Action StartGameAccepted;

        public int PlayerCount { get { return PlayerController.All.Count; } }
        public bool HasEnoughPlayers { get { return PlayerCount >= RequiredPlayers; } }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                foreach (PlayerController p in PlayerController.All) p.SetMovementLocked(true);
                PlayerController.Spawned += OnPlayerSpawned;
            }
        }

        public override void OnNetworkDespawn()
        {
            PlayerController.Spawned -= OnPlayerSpawned;
            if (Instance == this) Instance = null;
        }

        private void OnPlayerSpawned(PlayerController player)
        {
            player.SetMovementLocked(true);
        }

        /// <summary>Server only (host). Validates the request on the server, then the GameManager starts the can spin.</summary>
        public bool TryStartGame(out string error)
        {
            error = null;
            if (!IsServer)
            {
                error = "Only the host can start the game.";
                return false;
            }

            GameManager gameManager = GameManager.Instance;
            if (gameManager == null)
            {
                error = "The game manager is not ready yet.";
                return false;
            }

            if (!gameManager.ServerBeginGame(out error)) return false;

            StartGameAccepted?.Invoke();
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void NotifyRpc(string message)
        {
            NotificationReceived?.Invoke(message);
        }
    }
}
