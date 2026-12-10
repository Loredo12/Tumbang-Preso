using System.Collections.Generic;
using UnityEngine;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// Single reference point for the arena: spawn points, can position, slipper spawn and the throwing line.
    /// Later phases read positions from here instead of searching the scene.
    /// </summary>
    public class ArenaLayout : MonoBehaviour
    {
        public static ArenaLayout Instance { get; private set; }

        [SerializeField] private Transform[] runnerSpawnPoints;
        [SerializeField] private Transform tayaSpawnPoint;
        [SerializeField] private Transform canSpawnPoint;
        [SerializeField] private Transform slipperSpawnPoint;
        [SerializeField] private Transform throwingLine;
        [SerializeField] private Collider2D throwLineZone;
        [SerializeField] private CanController[] cans;

        public IReadOnlyList<Transform> RunnerSpawnPoints { get { return runnerSpawnPoints; } }
        public IReadOnlyList<CanController> Cans { get { return cans; } }
        public Vector2 TayaSpawn { get { return tayaSpawnPoint.position; } }
        public Vector2 CanSpawn { get { return canSpawnPoint.position; } }
        public Vector2 SlipperSpawn { get { return slipperSpawnPoint.position; } }
        public Transform ThrowingLine { get { return throwingLine; } }

        private void Awake()
        {
            Instance = this;
            GameLayers.ApplyCollisionRules();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public Vector2 GetRunnerSpawn(int index)
        {
            return runnerSpawnPoints[Mathf.Clamp(index, 0, runnerSpawnPoints.Length - 1)].position;
        }

        /// <summary>True when the point lies inside the throwing-line zone.</summary>
        /// <summary>True when the point is on the throwing line or within <paramref name="tolerance"/> units of it.</summary>
        public bool IsNearThrowingLine(Vector2 point, float tolerance)
        {
            if (throwLineZone == null) return false;
            if (throwLineZone.OverlapPoint(point)) return true;
            return tolerance > 0f && Vector2.Distance(point, throwLineZone.ClosestPoint(point)) <= tolerance;
        }

        public bool IsOnThrowingLine(Vector2 point)
        {
            return throwLineZone != null && throwLineZone.OverlapPoint(point);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            if (runnerSpawnPoints != null)
                foreach (Transform t in runnerSpawnPoints)
                    if (t != null) Gizmos.DrawWireSphere(t.position, 0.45f);

            Gizmos.color = Color.red;
            if (tayaSpawnPoint != null) Gizmos.DrawWireSphere(tayaSpawnPoint.position, 0.45f);

            Gizmos.color = Color.yellow;
            if (canSpawnPoint != null) Gizmos.DrawWireCube(canSpawnPoint.position, new Vector3(0.8f, 1.3f, 0f));
        }
    }
}
