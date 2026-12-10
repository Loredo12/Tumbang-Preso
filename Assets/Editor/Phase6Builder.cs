using UnityEditor;
using UnityEngine;

namespace TumbagPreso.EditorTools
{
    /// <summary>Phase 6: rebuilds the Player prefab with the pickup and catching components.</summary>
    public static class Phase6Builder
    {
        [MenuItem("TumbagPreso/Phase 6/Rebuild Player Prefab")]
        public static void Setup()
        {
            Sprite square = PrefabBuilder.EnsureSquareSprite();
            PrefabBuilder.EnsureGameSettings();
            GameObject player = PrefabBuilder.BuildPlayerPrefab(square);
            GameObject slipper = PrefabBuilder.BuildSlipperPrefab(square);
            GameObject gameManager = PrefabBuilder.BuildGameManagerPrefab();
            PrefabBuilder.BuildNetworkPrefabsList(player, slipper, gameManager);
            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Phase 6 prefabs rebuilt (pickup, catching, slipper icon).");
        }
    }
}
