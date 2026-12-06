using TumbagPreso.Configuration;
using TumbagPreso.Gameplay;
using TumbagPreso.Multiplayer;
using TumbagPreso.UI;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TumbagPreso.EditorTools
{
    /// <summary>Adds the Phase 4 pieces: GameManager prefab, the spinning can in the lobby, announcement banners.</summary>
    public static class Phase4Builder
    {
        [MenuItem("TumbagPreso/Phase 4/Setup Lobby And Arena")]
        public static void Setup()
        {
            Sprite square = PrefabBuilder.EnsureSquareSprite();
            GameSettings settings = PrefabBuilder.EnsureGameSettings();
            GameObject player = PrefabBuilder.BuildPlayerPrefab(square);
            GameObject gameManager = PrefabBuilder.BuildGameManagerPrefab();
            PrefabBuilder.BuildNetworkPrefabsList(player, gameManager);

            // ---------- Lobby scene ----------
            var lobby = EditorSceneManager.OpenScene(GameSceneBuilder.LobbyScenePath, OpenSceneMode.Single);
            if (GameObject.Find("SpinCan") == null)
                BuildSpinCan(square, settings.GetCan(CanType.Normal).color);

            var setup = Object.FindAnyObjectByType<NetworkManagerSetup>();
            var so = new SerializedObject(setup);
            so.FindProperty("gameManagerPrefab").objectReferenceValue = gameManager;
            so.ApplyModifiedPropertiesWithoutUndo();

            var lobbyUi = Object.FindAnyObjectByType<LobbyUI>();
            if (lobbyUi.transform.Find("Announcement") == null)
                UIBuilder.BuildAnnouncement(lobbyUi.transform, false);

            EditorSceneManager.MarkSceneDirty(lobby);
            EditorSceneManager.SaveScene(lobby);

            // ---------- Arena scene ----------
            var arena = EditorSceneManager.OpenScene(ArenaBuilder.ArenaScenePath, OpenSceneMode.Single);
            if (GameObject.Find("ArenaCanvas") == null)
                UIBuilder.BuildArenaCanvas();
            EditorSceneManager.MarkSceneDirty(arena);
            EditorSceneManager.SaveScene(arena);

            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Phase 4 setup complete (lobby spin can, game manager, announcements).");
        }

        private static void BuildSpinCan(Sprite square, Color canColor)
        {
            var root = new GameObject("SpinCan");
            root.transform.position = Vector3.zero;

            // Can body (same size as the arena cans)
            var body = new GameObject("CanBody");
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.7f, 1.2f, 1f);
            var bodyRender = body.AddComponent<SpriteRenderer>();
            bodyRender.sprite = square;
            bodyRender.color = canColor;
            bodyRender.sortingLayerName = GameLayers.SortObjects;
            bodyRender.sortingOrder = 5;

            // Pointer bar: starts at the can's top and shows which player the can points at
            var pointer = new GameObject("Pointer");
            pointer.transform.SetParent(root.transform, false);
            pointer.transform.localPosition = new Vector3(0f, 2.0f, 0f);
            pointer.transform.localScale = new Vector3(0.14f, 2.8f, 1f);
            var pointerRender = pointer.AddComponent<SpriteRenderer>();
            pointerRender.sprite = square;
            pointerRender.color = new Color(1f, 1f, 1f, 0.9f);
            pointerRender.sortingLayerName = GameLayers.SortObjects;
            pointerRender.sortingOrder = 6;

            root.AddComponent<NetworkObject>();
            root.AddComponent<CanSpinner>();
        }
    }
}
