using System;
using TumbagPreso.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace TumbagPreso.Multiplayer
{
    /// <summary>
    /// Scene-placed network object for the lobby. The server freezes lobby players in their circle slots,
    /// validates START GAME (host only, exactly 10 players) and broadcasts lobby notifications.
    /// Player count / list are derived from the synchronized player objects, so every peer sees the same data.
    /// </summary>
    public class LobbyManager : NetworkBehaviour
    {
        public static LobbyManager Instance { get; private set; }
        public const int RequiredPlayers = NetworkManagerSetup.MaxPlayers;

        /// <summary>Raised on every peer when the server sends a lobby notification.</summary>
        public event Action<string> NotificationReceived;

        /// <summary>Server only. Raised after START GAME has been validated (Phase 4 hooks the can spin in here).</summary>
        public event Action StartGameAccepted;

        public int PlayerCount => PlayerController.All.Count;
        public bool HasEnoughPlayers => PlayerCount >= RequiredPlayers;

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

        /// <summary>Server only (host). Validates the request on the server before accepting it.</summary>
        public bool TryStartGame(out string error)
        {
            error = null;
            if (!IsServer)
            {
                error = "Only the host can start the game.";
                return false;
            }
            if (!HasEnoughPlayers)
            {
                error = "Cannot start yet: " + PlayerCount + "/" + RequiredPlayers + " players joined.";
                return false;
            }

            StartGameAccepted?.Invoke();
            NotifyRpc("START GAME accepted - all " + RequiredPlayers + " players are ready! (Taya selection comes in Phase 4)");
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NotifyRpc(string message)
        {
            NotificationReceived?.Invoke(message);
        }
    }
}
