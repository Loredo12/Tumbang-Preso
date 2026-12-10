using System.IO;
using TMPro;
using TumbagPreso.Configuration;
using TumbagPreso.Gameplay;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

namespace TumbagPreso.EditorTools
{
    /// <summary>Creates the generated square sprite, settings asset, physics materials and all network prefabs (2D only).</summary>
    public static class PrefabBuilder
    {
        public const string SpritePath = "Assets/Sprites/Square.png";
        public const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        public const string NetworkPrefabsPath = "Assets/Prefabs/NetworkPrefabs.asset";
        public const string GameSettingsPath = "Assets/Configuration/GameSettings.asset";
        public const string SlipperMaterialPath = "Assets/Materials/ObjectMaterials/Slipper.physicsMaterial2D";
        public const string WallMaterialPath = "Assets/Materials/ObjectMaterials/Wall.physicsMaterial2D";

        // ------------------------------------------------------------------ assets

        public static Sprite EnsureSquareSprite()
        {
            Directory.CreateDirectory("Assets/Sprites");
            if (!File.Exists(SpritePath))
            {
                var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                var px = new Color32[32 * 32];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                File.WriteAllBytes(SpritePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(SpritePath);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        }

        public static GameSettings EnsureGameSettings()
        {
            Directory.CreateDirectory("Assets/Configuration");
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(GameSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<GameSettings>();
                AssetDatabase.CreateAsset(settings, GameSettingsPath);
                AssetDatabase.SaveAssets();
            }
            return settings;
        }

        public static PhysicsMaterial2D EnsurePhysicsMaterial(string path, float friction, float bounciness)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
            if (material == null)
            {
                material = new PhysicsMaterial2D(Path.GetFileNameWithoutExtension(path));
                AssetDatabase.CreateAsset(material, path);
            }
            material.friction = friction;
            material.bounciness = bounciness;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        // ------------------------------------------------------------------ prefabs

        public static GameObject BuildPlayerPrefab(Sprite square)
        {
            Directory.CreateDirectory("Assets/Prefabs");

            var go = new GameObject("Player");
            go.transform.localScale = new Vector3(0.8f, 0.8f, 1f);
            SetLayer(go, GameLayers.Players);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.sortingLayerName = GameLayers.SortPlayers;
            sr.sortingOrder = 10;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;

            go.AddComponent<NetworkObject>();
            ConfigureNetworkTransform(go.AddComponent<NetworkTransform>(), false);

            var nrb = go.AddComponent<NetworkRigidbody2D>();
            nrb.UseRigidBodyForMotion = true;

            go.AddComponent<PlayerController>();
            go.AddComponent<ThrowingSystem>();
            go.AddComponent<PickupSystem>();
            go.AddComponent<TayaController>();

            // Slipper icon shown on the Taya while she holds a slipper
            var heldIcon = new GameObject("HeldSlipper");
            heldIcon.transform.SetParent(go.transform, false);
            heldIcon.transform.localPosition = new Vector3(0.75f, 0.55f, 0f);
            heldIcon.transform.localScale = new Vector3(0.7f, 0.3f, 1f);
            var heldRender = heldIcon.AddComponent<SpriteRenderer>();
            heldRender.sprite = square;
            heldRender.color = Color.white;
            heldRender.sortingLayerName = GameLayers.SortPlayers;
            heldRender.sortingOrder = 12;
            heldIcon.SetActive(false);

            // Aim indicator: only shown to the owning player while aiming
            var aimPivot = new GameObject("AimPivot");
            aimPivot.transform.SetParent(go.transform, false);
            var aimBar = new GameObject("AimBar");
            aimBar.transform.SetParent(aimPivot.transform, false);
            aimBar.transform.localPosition = new Vector3(2.5f, 0f, 0f);
            aimBar.transform.localScale = new Vector3(4f, 0.08f, 1f);
            var aimRender = aimBar.AddComponent<SpriteRenderer>();
            aimRender.sprite = square;
            aimRender.color = new Color(1f, 0.9f, 0.2f, 0.85f);
            aimRender.sortingLayerName = GameLayers.SortEffects;
            aimRender.sortingOrder = 1;
            aimPivot.SetActive(false);

            // Player number shown above the square (world-space TextMeshPro, no collider).
            var labelGo = new GameObject("NumberLabel");
            labelGo.transform.SetParent(go.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            var label = labelGo.AddComponent<TextMeshPro>();
            label.text = "1";
            label.fontSize = 6f;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.color = Color.white;
            label.sortingLayerID = SortingLayer.NameToID(GameLayers.SortPlayers);
            label.sortingOrder = 20;
            label.rectTransform.sizeDelta = new Vector2(5f, 1f);

            return SavePrefab(go, PlayerPrefabPath);
        }

        public static GameObject BuildCanPrefab(Sprite square, string prefabName, CanType type, GameSettings settings)
        {
            Directory.CreateDirectory("Assets/Prefabs");

            var go = new GameObject(prefabName);
            go.transform.localScale = new Vector3(0.7f, 1.2f, 1f);
            SetLayer(go, GameLayers.Can);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = settings.GetCan(type).color;
            sr.sortingLayerName = GameLayers.SortObjects;
            sr.sortingOrder = 5;

            go.AddComponent<BoxCollider2D>().size = Vector2.one;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;

            go.AddComponent<NetworkObject>();
            ConfigureNetworkTransform(go.AddComponent<NetworkTransform>(), true);

            var can = go.AddComponent<CanController>();
            var so = new SerializedObject(can);
            so.FindProperty("settings").objectReferenceValue = settings;
            so.FindProperty("defaultType").enumValueIndex = (int)type;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, "Assets/Prefabs/" + prefabName + ".prefab");
        }

        public static GameObject BuildSlipperPrefab(Sprite square)
        {
            Directory.CreateDirectory("Assets/Prefabs");
            PhysicsMaterial2D material = EnsurePhysicsMaterial(SlipperMaterialPath, 0.4f, 0.35f);

            var go = new GameObject("Slipper");
            go.transform.localScale = new Vector3(0.5f, 0.22f, 1f);
            SetLayer(go, GameLayers.Slipper);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = Color.white;
            sr.sortingLayerName = GameLayers.SortObjects;
            sr.sortingOrder = 6;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
            col.sharedMaterial = material;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.linearDamping = 1.5f;
            rb.angularDamping = 1f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            go.AddComponent<NetworkObject>();
            ConfigureNetworkTransform(go.AddComponent<NetworkTransform>(), true);
            var nrb = go.AddComponent<NetworkRigidbody2D>();
            nrb.UseRigidBodyForMotion = true;

            go.AddComponent<SlipperController>();

            return SavePrefab(go, "Assets/Prefabs/Slipper.prefab");
        }

        public static GameObject BuildGameManagerPrefab()
        {
            Directory.CreateDirectory("Assets/Prefabs");
            var go = new GameObject("GameManager");
            go.AddComponent<NetworkObject>();
            var gm = go.AddComponent<GameManager>();
            var gmSo = new SerializedObject(gm);
            gmSo.FindProperty("settings").objectReferenceValue = EnsureGameSettings();
            gmSo.FindProperty("slipperPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Slipper.prefab");
            gmSo.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(go, "Assets/Prefabs/GameManager.prefab");
        }

        public static NetworkPrefabsList BuildNetworkPrefabsList(params GameObject[] prefabs)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, NetworkPrefabsPath);
            }

            foreach (GameObject prefab in prefabs)
            {
                bool found = false;
                foreach (var entry in list.PrefabList)
                    if (entry.Prefab == prefab) found = true;
                if (!found) list.Add(new NetworkPrefab { Prefab = prefab });
            }

            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();
            return list;
        }

        // ------------------------------------------------------------------ helpers

        private static void SetLayer(GameObject go, string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0) go.layer = layer;
            else Debug.LogWarning("[TumbagPreso] Layer not found: " + layerName + " (run TumbagPreso > Phase 3 > Configure Layers And Physics)");
        }

        private static void ConfigureNetworkTransform(NetworkTransform nt, bool syncRotationZ)
        {
            nt.SyncPositionZ = false;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleY = false;
            nt.SyncRotAngleZ = syncRotationZ;
            nt.SyncScaleX = false;
            nt.SyncScaleY = false;
            nt.SyncScaleZ = false;
            nt.Interpolate = true;
        }

        private static GameObject SavePrefab(GameObject go, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
