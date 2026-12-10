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

        [Header("Pickup and catching")]
        [SerializeField] private float pickupSeconds = 30f;
        [SerializeField] private float pickupRadius = 0.9f;
        [SerializeField] private float tagRadius = 0.95f;

        /// <summary>Seconds a runner has to pick up a missed slipper before being eliminated.</summary>
        public float PickupSeconds { get { return pickupSeconds; } }

        /// <summary>How close (world units) a player must be to a slipper to pick it up.</summary>
        public float PickupRadius { get { return pickupRadius; } }

        /// <summary>How close the Taya must be to a runner to tag them.</summary>
        public float TagRadius { get { return tagRadius; } }

        [Header("Round timer")]
        [SerializeField] private float roundSeconds = 600f;

        /// <summary>Length of a round in seconds (10 minutes = 600).</summary>
        public float RoundSeconds { get { return roundSeconds; } }

        [Header("Balance")]
        [Tooltip("Seconds the Taya stays frozen at the start of a round so the runners can spread out. 0 = no head start.")]
        [SerializeField] private float tayaStartDelaySeconds = 5f;

        /// <summary>Seconds the Taya cannot move at the start of a round (runners' head start).</summary>
        public float TayaStartDelaySeconds { get { return Mathf.Max(0f, tayaStartDelaySeconds); } }

        /// <summary>Aiming time for a given elapsed round time: 5s, then one second less every full minute, never below 1s.</summary>
        public float GetAimSeconds(double elapsedSeconds)
        {
            float minutes = Mathf.Floor((float)(elapsedSeconds / 60.0));
            return Mathf.Max(minAimSeconds, initialAimSeconds - minutes * aimReductionPerMinute);
        }

        [Header("Throwing line")]
        [SerializeField] private float throwLineTolerance = 0.4f;

        /// <summary>Aiming starts on the line and is kept while the runner stays within this many units of it (0 = strict).</summary>
        public float ThrowLineTolerance { get { return Mathf.Max(0f, throwLineTolerance); } }

        [Header("Runner coin rewards (by total points, paid once when the round ends)")]
        [SerializeField] private int runnerCoins0to24 = 1;
        [SerializeField] private int runnerCoins25to49 = 5;
        [SerializeField] private int runnerCoins50to99 = 7;
        [SerializeField] private int runnerCoins100to200 = 10;
        [SerializeField] private int runnerCoins201Plus = 15;

        [Header("Taya coin rewards (by runners caught)")]
        [SerializeField] private int tayaCoins0to1 = 10;
        [Tooltip("NOT SPECIFIED in the design. Provisional value - waiting for the owner to confirm.")]
        [SerializeField] private int tayaCoins2to4 = 10;
        [SerializeField] private int tayaCoins5to6 = 15;
        [SerializeField] private int tayaCoins7 = 25;
        [SerializeField] private int tayaCoins8 = 35;
        [Tooltip("NOT SPECIFIED in the design. Provisional value - waiting for the owner to confirm.")]
        [SerializeField] private int tayaCoins9 = 35;

        /// <summary>Runner coins from total points only, per the design table. The other arguments are kept for callers and ignored.</summary>
        public int CalculateRunnerCoins(int points, bool survived, bool runnersWon)
        {
            if (points <= 24) return runnerCoins0to24;
            if (points <= 49) return runnerCoins25to49;
            if (points <= 99) return runnerCoins50to99;
            if (points <= 200) return runnerCoins100to200;
            return runnerCoins201Plus;
        }

        /// <summary>Taya coins from the number of runners caught (tagged) only, per the design table. Other arguments are kept for callers and ignored.</summary>
        public int CalculateTayaCoins(int tagEliminations, int timeoutEliminations, bool tayaWon)
        {
            int caught = Mathf.Max(0, tagEliminations);
            if (caught <= 1) return tayaCoins0to1;
            if (caught <= 4) return tayaCoins2to4;
            if (caught <= 6) return tayaCoins5to6;
            if (caught == 7) return tayaCoins7;
            if (caught == 8) return tayaCoins8;
            return tayaCoins9;
        }

        public CanDefinition GetCan(CanType type)
        {
            foreach (CanDefinition def in cans)
                if (def.type == type) return def;
            return cans[0];
        }
    }
}
