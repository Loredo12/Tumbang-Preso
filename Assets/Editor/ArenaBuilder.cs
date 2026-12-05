using System.Collections.Generic;
using TumbagPreso.Configuration;
using TumbagPreso.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TumbagPreso.EditorTools
{
    /// <summary>Builds the GameArena scene: ground, boundaries, throwing line, spawn points, cans and slipper.</summary>
    public static class ArenaBuilder
    {
        public const string ArenaScenePath = "Assets/Scenes/GameArena.unity";

        // Arena geometry (world units; the camera shows 32 x 18)
        private const float HalfWidth = 14f;
        private const float HalfHeight = 7f;
        private static readonly Vector2 CanPosition = new Vector2(0f, 2.5f);
        private const float ThrowLineY = -3.5f;
        private const float RunnerRowY = -5.5f;

        [MenuItem("TumbagPreso/Phase 3/Build Arena Scene")]
        public static void BuildPhase3()
        {
            Sprite square = PrefabBuilder.EnsureSquareSprite();
            GameSettings settings = PrefabBuilder.EnsureGameSettings();
            PhysicsMaterial2D wallMaterial = PrefabBuilder.EnsurePhysicsMaterial(PrefabBuilder.WallMaterialPath, 0.2f, 0.4f);

            GameObject playerPrefab = PrefabBuilder.BuildPlayerPrefab(square);
            GameObject canNormal = PrefabBuilder.BuildCanPrefab(square, "Can_Normal", CanType.Normal, settings);
            GameObject canGold = PrefabBuilder.BuildCanPrefab(square, "Can_Gold", CanType.Gold, settings);
            GameObject canDiamond = PrefabBuilder.BuildCanPrefab(square, "Can_Diamond", CanType.Diamond, settings);
            GameObject slipperPrefab = PrefabBuilder.BuildSlipperPrefab(square);
            PrefabBuilder.BuildNetworkPrefabsList(playerPrefab, canNormal, canGold, canDiamond, slipperPrefab);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Save + register the scene first so in-scene NetworkObjects get a valid build index.
            EditorSceneManager.SaveScene(scene, ArenaScenePath);
            GameSceneBuilder.SetBuildScenes(GameSceneBuilder.LobbyScenePath, ArenaScenePath, GameSceneBuilder.TestScenePath);

            GameSceneBuilder.CreateCamera(9f);

            Transform environment = new GameObject("Environment").transform;
            Transform boundary = new GameObject("Boundary").transform;
            Transform spawnPoints = new GameObject("SpawnPoints").transform;
            Transform cansRoot = new GameObject("Cans").transform;
            Transform throwing = new GameObject("ThrowingLine").transform;
            throwing.position = new Vector3(0f, ThrowLineY, 0f);

            // ---------- Background + ground ----------
            MakeRect("Background", environment, square, Vector2.zero, new Vector2(70f, 40f), new Color(0.05f, 0.06f, 0.09f), GameLayers.SortBackground, 0, null);
            MakeRect("Ground", environment, square, Vector2.zero, new Vector2(HalfWidth * 2f, HalfHeight * 2f), new Color(0.23f, 0.20f, 0.15f), GameLayers.SortGround, 0, null);
            MakeRect("CanZone", environment, square, CanPosition, new Vector2(4.4f, 4.4f), new Color(0.29f, 0.25f, 0.18f), GameLayers.SortGround, 1, null);

            var ring = new GameObject("CanRing").transform;
            ring.SetParent(environment, false);
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2f;
                Vector2 p = CanPosition + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.4f;
                MakeRect("RingDot_" + i, ring, square, p, new Vector2(0.12f, 0.12f), new Color(0.45f, 0.40f, 0.30f), GameLayers.SortGround, 2, null);
            }

            // ---------- Boundaries (static 2D colliders) ----------
            Color wallColor = new Color(0.32f, 0.29f, 0.24f);
            MakeWall("Wall_Top", boundary, square, new Vector2(0f, HalfHeight + 0.5f), new Vector2(HalfWidth * 2f + 2f, 1f), wallColor, wallMaterial);
            MakeWall("Wall_Bottom", boundary, square, new Vector2(0f, -HalfHeight - 0.5f), new Vector2(HalfWidth * 2f + 2f, 1f), wallColor, wallMaterial);
            MakeWall("Wall_Left", boundary, square, new Vector2(-HalfWidth - 0.5f, 0f), new Vector2(1f, HalfHeight * 2f + 2f), wallColor, wallMaterial);
            MakeWall("Wall_Right", boundary, square, new Vector2(HalfWidth + 0.5f, 0f), new Vector2(1f, HalfHeight * 2f + 2f), wallColor, wallMaterial);

            // ---------- Throwing line (visual + trigger zone) ----------
            MakeRect("LineVisual", throwing, square, new Vector2(0f, ThrowLineY), new Vector2(10f, 0.14f), new Color(0.95f, 0.95f, 0.88f), GameLayers.SortGround, 4, null);
            SpriteRenderer zoneRender = MakeRect("LineZone", throwing, square, new Vector2(0f, ThrowLineY), new Vector2(10f, 0.9f), new Color(1f, 1f, 1f, 0.08f), GameLayers.SortGround, 3, GameLayers.ThrowLine);
            var zoneCollider = zoneRender.gameObject.AddComponent<BoxCollider2D>();
            zoneCollider.size = Vector2.one;
            zoneCollider.isTrigger = true;

            // ---------- Spawn points ----------
            Transform tayaSpawn = MakeRect("TayaSpawn", spawnPoints, square, new Vector2(1.6f, CanPosition.y), new Vector2(0.9f, 0.9f), new Color(0.55f, 0.22f, 0.22f), GameLayers.SortGround, 5, null).transform;
            var runnerSpawns = new List<Transform>();
            for (int i = 0; i < 9; i++)
            {
                Vector2 pos = new Vector2(-4f + i, RunnerRowY);
                runnerSpawns.Add(MakeRect("RunnerSpawn_" + (i + 1), spawnPoints, square, pos, new Vector2(0.9f, 0.9f), new Color(0.20f, 0.26f, 0.38f), GameLayers.SortGround, 5, null).transform);
            }
            Transform canSpawn = new GameObject("CanSpawn").transform;
            canSpawn.SetParent(spawnPoints, false);
            canSpawn.position = CanPosition;
            Transform slipperSpawn = new GameObject("SlipperSpawn").transform;
            slipperSpawn.SetParent(spawnPoints, false);
            slipperSpawn.position = new Vector2(0f, -4.5f);

            // ---------- Cans (one of each type) and slipper ----------
            CanController normal = Place(canNormal, cansRoot, CanPosition, "Can_Normal").GetComponent<CanController>();
            CanController gold = Place(canGold, cansRoot, new Vector2(-4.5f, CanPosition.y), "Can_Gold").GetComponent<CanController>();
            CanController diamond = Place(canDiamond, cansRoot, new Vector2(4.5f, CanPosition.y), "Can_Diamond").GetComponent<CanController>();
            Place(slipperPrefab, null, slipperSpawn.position, "Slipper");

            // ---------- ArenaLayout ----------
            var layout = new GameObject("ArenaLayout").AddComponent<ArenaLayout>();
            var so = new SerializedObject(layout);
            SerializedProperty runners = so.FindProperty("runnerSpawnPoints");
            runners.arraySize = runnerSpawns.Count;
            for (int i = 0; i < runnerSpawns.Count; i++) runners.GetArrayElementAtIndex(i).objectReferenceValue = runnerSpawns[i];
            so.FindProperty("tayaSpawnPoint").objectReferenceValue = tayaSpawn;
            so.FindProperty("canSpawnPoint").objectReferenceValue = canSpawn;
            so.FindProperty("slipperSpawnPoint").objectReferenceValue = slipperSpawn;
            so.FindProperty("throwingLine").objectReferenceValue = throwing;
            so.FindProperty("throwLineZone").objectReferenceValue = zoneCollider;
            SerializedProperty canProp = so.FindProperty("cans");
            canProp.arraySize = 3;
            canProp.GetArrayElementAtIndex(0).objectReferenceValue = normal;
            canProp.GetArrayElementAtIndex(1).objectReferenceValue = gold;
            canProp.GetArrayElementAtIndex(2).objectReferenceValue = diamond;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ArenaScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Phase 3 arena scene built: " + ArenaScenePath);
        }

        // ------------------------------------------------------------------ helpers

        private static SpriteRenderer MakeRect(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size, Color color, string sortingLayer, int order, string layerName)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            if (!string.IsNullOrEmpty(layerName))
            {
                int layer = LayerMask.NameToLayer(layerName);
                if (layer >= 0) go.layer = layer;
            }
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = order;
            return sr;
        }

        private static void MakeWall(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size, Color color, PhysicsMaterial2D material)
        {
            SpriteRenderer sr = MakeRect(name, parent, sprite, pos, size, color, GameLayers.SortGround, 10, GameLayers.Boundary);
            var col = sr.gameObject.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
            col.sharedMaterial = material;
        }

        private static GameObject Place(GameObject prefab, Transform parent, Vector2 pos, string name)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go;
        }
    }
}
