using TumbagPreso.Configuration;
using UnityEditor;
using UnityEngine;

namespace TumbagPreso.EditorTools
{
    /// <summary>Phase 8: shortcuts that choose which can type is used in a round (Normal 25, Gold 35, Diamond 50 points by default).</summary>
    public static class Phase8Builder
    {
        [MenuItem("TumbagPreso/Testing/Round Can = Normal")]
        public static void CanNormal() { SetCan(CanType.Normal); }

        [MenuItem("TumbagPreso/Testing/Round Can = Gold")]
        public static void CanGold() { SetCan(CanType.Gold); }

        [MenuItem("TumbagPreso/Testing/Round Can = Diamond")]
        public static void CanDiamond() { SetCan(CanType.Diamond); }

        private static void SetCan(CanType type)
        {
            GameSettings settings = PrefabBuilder.EnsureGameSettings();
            var so = new SerializedObject(settings);
            so.FindProperty("roundCanType").enumValueIndex = (int)type;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Round can type is now " + type);
        }
    }
}
