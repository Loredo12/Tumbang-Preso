using TumbagPreso.Configuration;
using TumbagPreso.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TumbagPreso.EditorTools
{
    /// <summary>Phase 7: adds the round timer to the arena HUD and provides test shortcuts for the round length.</summary>
    public static class Phase7Builder
    {
        [MenuItem("TumbagPreso/Phase 7/Setup Arena HUD")]
        public static void Setup()
        {
            var arena = EditorSceneManager.OpenScene(ArenaBuilder.ArenaScenePath, OpenSceneMode.Single);
            GameUI hud = Object.FindAnyObjectByType<GameUI>();
            if (hud == null)
            {
                GameObject canvas = GameObject.Find("ArenaCanvas");
                if (canvas != null) hud = UIBuilder.BuildGameHud(canvas.transform);
            }
            if (hud != null) UIBuilder.AddTimerToHud(hud);

            EditorSceneManager.MarkSceneDirty(arena);
            EditorSceneManager.SaveScene(arena);
            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Phase 7 HUD ready (round timer).");
        }

        [MenuItem("TumbagPreso/Testing/Round Length = 20 seconds (test)")]
        public static void Round20()
        {
            SetRoundSeconds(20f);
        }

        [MenuItem("TumbagPreso/Testing/Round Length = 600 seconds (real game)")]
        public static void Round600()
        {
            SetRoundSeconds(600f);
        }

        private static void SetRoundSeconds(float seconds)
        {
            GameSettings settings = PrefabBuilder.EnsureGameSettings();
            var so = new SerializedObject(settings);
            so.FindProperty("roundSeconds").floatValue = seconds;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Round length is now " + seconds + " seconds.");
        }
    }
}
