using System.Collections.Generic;
using TumbagPreso.Multiplayer;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TumbagPreso.EditorTools
{
    /// <summary>Builds the Phase 1 network test scene and the Phase 2 Lobby scene.</summary>
    public static class GameSceneBuilder
    {
        public const string TestScenePath = "Assets/Scenes/NetworkTest.unity";
        public const string LobbyScenePath = "Assets/Scenes/Lobby.unity";

        // ------------------------------------------------------------------
        // Phase 1: network test scene
        // ------------------------------------------------------------------
        [MenuItem("TumbagPreso/Phase 1/Build Network Test Scene")]
        public static void BuildPhase1()
        {
            Sprite square = PrefabBuilder.EnsureSquareSprite();
            GameObject playerPrefab = PrefabBuilder.BuildPlayerPrefab(square);
            NetworkPrefabsList prefabList = PrefabBuilder.BuildNetworkPrefabsList(playerPrefab);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera(8f);

            Color wallColor = new Color(0.35f, 0.38f, 0.45f);
            MakeRect("Floor", null, square, new Vector2(0f, 0f), new Vector2(28f, 14f), new Color(0.18f, 0.20f, 0.25f), -10, false);
            MakeRect("Wall_Top", null, square, new Vector2(0f, 7.5f), new Vector2(30f, 1f), wallColor, -5, true);
            MakeRect("Wall_Bottom", null, square, new Vector2(0f, -7.5f), new Vector2(30f, 1f), wallColor, -5, true);
            MakeRect("Wall_Left", null, square, new Vector2(-14.5f, 0f), new Vector2(1f, 16f), wallColor, -5, true);
            MakeRect("Wall_Right", null, square, new Vector2(14.5f, 0f), new Vector2(1f, 16f), wallColor, -5, true);

            CreateNetworkManager(playerPrefab, prefabList, true);

            EditorSceneManager.SaveScene(scene, TestScenePath);
            PlayerSettings.runInBackground = true;
            SetBuildScenes(LobbyScenePath, TestScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Phase 1 scene built: " + TestScenePath);
        }

        // ------------------------------------------------------------------
        // Phase 2: lobby scene
        // ------------------------------------------------------------------
        [MenuItem("TumbagPreso/Phase 2/Build Lobby Scene")]
        public static void BuildPhase2()
        {
            Sprite square = PrefabBuilder.EnsureSquareSprite();
            GameObject playerPrefab = PrefabBuilder.BuildPlayerPrefab(square);
            NetworkPrefabsList prefabList = PrefabBuilder.BuildNetworkPrefabsList(playerPrefab);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Save + register the scene first so in-scene NetworkObjects get a valid build index.
            EditorSceneManager.SaveScene(scene, LobbyScenePath);
            SetBuildScenes(LobbyScenePath, TestScenePath);
            CreateCamera(9f);

            // Background + lobby floor
            MakeRect("LobbyBackground", null, square, Vector2.zero, new Vector2(70f, 40f), new Color(0.06f, 0.08f, 0.12f), -30, false);
            MakeRect("LobbyFloor", null, square, Vector2.zero, new Vector2(22f, 13f), new Color(0.12f, 0.15f, 0.21f), -20, false);

            // Decorative ring + one pad per lobby slot (circular formation)
            const float radius = 4f;
            var ringParent = new GameObject("PlayerRing").transform;
            for (int i = 0; i < 48; i++)
            {
                float a = i / 48f * Mathf.PI * 2f;
                Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                MakeRect("RingDot_" + i, ringParent, square, p, new Vector2(0.12f, 0.12f), new Color(0.28f, 0.33f, 0.42f), -15, false);
            }
            var padParent = new GameObject("SlotPads").transform;
            for (int slot = 0; slot < NetworkManagerSetup.MaxPlayers; slot++)
            {
                Vector2 pos = NetworkManagerSetup.GetSlotPosition(slot, radius);
                MakeRect("SlotPad_" + (slot + 1).ToString("00"), padParent, square, pos, new Vector2(1.3f, 1.3f), new Color(0.20f, 0.25f, 0.33f), -10, false);
            }

            // Networking + lobby logic
            CreateNetworkManager(playerPrefab, prefabList, false);
            var lobbyGo = new GameObject("LobbyManager");
            lobbyGo.AddComponent<NetworkObject>();
            lobbyGo.AddComponent<LobbyManager>();

            // Canvas UI
            UIBuilder.BuildLobbyUI();

            EditorSceneManager.SaveScene(scene, LobbyScenePath);
            PlayerSettings.runInBackground = true;
            SetBuildScenes(LobbyScenePath, TestScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Phase 2 lobby scene built: " + LobbyScenePath);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------
        public static void CreateCamera(float orthoSize)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = orthoSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
            camGo.AddComponent<AudioListener>();
        }

        private static void CreateNetworkManager(GameObject playerPrefab, NetworkPrefabsList prefabList, bool showDebugPanel)
        {
            var nmGo = new GameObject("NetworkManager");
            var nm = nmGo.AddComponent<NetworkManager>();
            var transport = nmGo.AddComponent<UnityTransport>();
            var setup = nmGo.AddComponent<NetworkManagerSetup>();

            if (nm.NetworkConfig == null) nm.NetworkConfig = new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = transport;
            nm.NetworkConfig.PlayerPrefab = playerPrefab;
            nm.NetworkConfig.ConnectionApproval = true;
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);
            nm.RunInBackground = true;
            transport.SetConnectionData("127.0.0.1", 7777, "0.0.0.0");

            var so = new SerializedObject(setup);
            so.FindProperty("showDebugPanel").boolValue = showDebugPanel;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void MakeRect(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size, Color color, int order, bool collider)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            if (collider) go.AddComponent<BoxCollider2D>().size = Vector2.one;
        }

        /// <summary>Puts the given scenes first (in order) in Build Settings and keeps every other scene after them.</summary>
        public static void SetBuildScenes(params string[] orderedFirst)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (string path in orderedFirst) scenes.RemoveAll(s => s.path == path);

            int index = 0;
            foreach (string path in orderedFirst)
            {
                if (System.IO.File.Exists(path))
                    scenes.Insert(index++, new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
