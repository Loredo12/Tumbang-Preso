using TumbagPreso.Configuration;
using TumbagPreso.Multiplayer;
using TumbagPreso.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TumbagPreso.EditorTools
{
    /// <summary>Phase 5: rebuilds the prefabs (aiming, slipper physics, GameManager references) and adds the HUD to the arena.</summary>
    public static class Phase5Builder
    {
        [MenuItem("TumbagPreso/Phase 5/Setup Prefabs And Arena")]
        public static void Setup()
        {
            Sprite square = PrefabBuilder.EnsureSquareSprite();
            PrefabBuilder.EnsureGameSettings();
            GameObject player = PrefabBuilder.BuildPlayerPrefab(square);
            GameObject slipper = PrefabBuilder.BuildSlipperPrefab(square);
            GameObject gameManager = PrefabBuilder.BuildGameManagerPrefab();
            PrefabBuilder.BuildNetworkPrefabsList(player, slipper, gameManager);

            var arena = EditorSceneManager.OpenScene(ArenaBuilder.ArenaScenePath, OpenSceneMode.Single);

            // Runners now receive their own slipper from the server, so the Phase 3 sample slipper is removed.
            GameObject sample = GameObject.Find("Slipper");
            if (sample != null) Object.DestroyImmediate(sample);

            GameObject canvas = GameObject.Find("ArenaCanvas");
            if (canvas != null && canvas.transform.Find("GameHud") == null)
                UIBuilder.BuildGameHud(canvas.transform);

            EditorSceneManager.MarkSceneDirty(arena);
            EditorSceneManager.SaveScene(arena);
            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Phase 5 setup complete (aiming, throwing, HUD).");
        }

        [MenuItem("TumbagPreso/Testing/Required Players = 2 (solo test)")]
        public static void RequirePlayers2()
        {
            SetRequiredPlayers(2);
        }

        [MenuItem("TumbagPreso/Testing/Required Players = 10 (real game)")]
        public static void RequirePlayers10()
        {
            SetRequiredPlayers(10);
        }

        private static void SetRequiredPlayers(int count)
        {
            var scene = EditorSceneManager.OpenScene(GameSceneBuilder.LobbyScenePath, OpenSceneMode.Single);
            var setup = Object.FindAnyObjectByType<NetworkManagerSetup>();
            var so = new SerializedObject(setup);
            so.FindProperty("requiredPlayers").intValue = count;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TumbagPreso] Players required to press START GAME is now " + count + ".");
        }
    }
}
