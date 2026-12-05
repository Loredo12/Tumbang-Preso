using System.Collections.Generic;
using TumbagPreso.Gameplay;
using UnityEditor;
using UnityEngine;

namespace TumbagPreso.EditorTools
{
    /// <summary>Adds the physics layers and sorting layers used by the arena and applies the 2D collision rules.</summary>
    public static class ProjectLayerSetup
    {
        [MenuItem("TumbagPreso/Phase 3/Configure Layers And Physics")]
        public static void Configure()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            EnsureLayers(tagManager, GameLayers.AllLayerNames);
            EnsureSortingLayers(tagManager, GameLayers.AllSortingLayerNames);
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            GameLayers.ApplyCollisionRules();
            Debug.Log("[TumbagPreso] Layers, sorting layers and 2D collision rules configured.");
        }

        private static void EnsureLayers(SerializedObject tagManager, string[] names)
        {
            SerializedProperty layers = tagManager.FindProperty("layers");
            foreach (string layerName in names)
            {
                bool found = false;
                for (int i = 0; i < layers.arraySize; i++)
                    if (layers.GetArrayElementAtIndex(i).stringValue == layerName) found = true;
                if (found) continue;

                for (int i = 8; i < layers.arraySize; i++)
                {
                    SerializedProperty slot = layers.GetArrayElementAtIndex(i);
                    if (string.IsNullOrEmpty(slot.stringValue))
                    {
                        slot.stringValue = layerName;
                        break;
                    }
                }
            }
        }

        private static void EnsureSortingLayers(SerializedObject tagManager, string[] names)
        {
            SerializedProperty sorting = tagManager.FindProperty("m_SortingLayers");
            var existingNames = new HashSet<string>();
            var usedIds = new HashSet<int>();
            for (int i = 0; i < sorting.arraySize; i++)
            {
                SerializedProperty e = sorting.GetArrayElementAtIndex(i);
                existingNames.Add(e.FindPropertyRelative("name").stringValue);
                usedIds.Add(e.FindPropertyRelative("uniqueID").intValue);
            }

            int nextId = 1000;
            foreach (string sortName in names)
            {
                if (existingNames.Contains(sortName)) continue;
                while (usedIds.Contains(nextId)) nextId++;

                sorting.InsertArrayElementAtIndex(sorting.arraySize);
                SerializedProperty element = sorting.GetArrayElementAtIndex(sorting.arraySize - 1);
                element.FindPropertyRelative("name").stringValue = sortName;
                element.FindPropertyRelative("uniqueID").intValue = nextId;
                element.FindPropertyRelative("locked").boolValue = false;
                usedIds.Add(nextId);
            }
        }
    }
}
