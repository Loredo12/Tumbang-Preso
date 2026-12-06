using System;
using UnityEngine;

namespace TumbagPreso.Configuration
{
    public enum CanType
    {
        Normal = 0,
        Gold = 1,
        Diamond = 2
    }

    /// <summary>Appearance and score value of one can type.</summary>
    [Serializable]
    public class CanDefinition
    {
        public CanType type;
        public string displayName;
        public Color color = Color.gray;
        public int points;

        public CanDefinition() { }

        public CanDefinition(CanType type, string displayName, Color color, int points)
        {
            this.type = type;
            this.displayName = displayName;
            this.color = color;
            this.points = points;
        }
    }

    /// <summary>
    /// Central, designer-editable game configuration. Phase 3 holds the can types;
    /// timers, speed bonus and rewards are added by the phases that use them.
    /// </summary>
    [CreateAssetMenu(fileName = "GameSettings", menuName = "TumbagPreso/Game Settings")]
    public class GameSettings : ScriptableObject
    {
        [SerializeField]
        private CanDefinition[] cans =
        {
            new CanDefinition(CanType.Normal, "Normal Can", new Color(0.62f, 0.62f, 0.65f), 25),
            new CanDefinition(CanType.Gold, "Gold Can", new Color(1.00f, 0.84f, 0.10f), 35),
            new CanDefinition(CanType.Diamond, "Diamond Can", new Color(0.20f, 0.95f, 1.00f), 50)
        };

        [Header("Aiming and throwing")]
        [SerializeField] private float initialAimSeconds = 5f;
        [SerializeField] private float aimReductionPerMinute = 1f;
        [SerializeField] private float minAimSeconds = 1f;
        [SerializeField] private float throwSpeed = 14f;

        [Header("Round")]
        [SerializeField] private CanType roundCanType = CanType.Normal;
        [SerializeField] private float speedBonusPerHit = 0.5f;

        public float ThrowSpeed { get { return throwSpeed; } }
        public float SpeedBonusPerHit { get { return speedBonusPerHit; } }
        public CanType RoundCanType { get { return roundCanType; } }

        /// <summary>Aiming time for a given elapsed round time: 5s, then one second less every full minute, never below 1s.</summary>
        public float GetAimSeconds(double elapsedSeconds)
        {
            float minutes = Mathf.Floor((float)(elapsedSeconds / 60.0));
            return Mathf.Max(minAimSeconds, initialAimSeconds - minutes * aimReductionPerMinute);
        }

        public CanDefinition GetCan(CanType type)
        {
            foreach (CanDefinition def in cans)
                if (def.type == type) return def;
            return cans[0];
        }
    }
}
