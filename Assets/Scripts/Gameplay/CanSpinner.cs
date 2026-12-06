using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// The spinning can in the middle of the lobby circle. The server picks the final angle; every peer animates the
    /// same spin locally from the same server start time (so all players see the same can stop at the same moment).
    /// The can's top (local +Y) and its pointer bar show who was selected.
    /// </summary>
    public class CanSpinner : NetworkBehaviour
    {
        public static CanSpinner Instance { get; private set; }

        [SerializeField] private float spinDuration = 5f;
        [SerializeField] private int extraTurns = 4;

        /// <summary>Final resting angle in degrees. Synced so late peers show the can already stopped.</summary>
        public NetworkVariable<float> RestAngle = new NetworkVariable<float>(0f);

        public bool IsSpinning { get; private set; }

        /// <summary>Raised on every peer when the spin animation has finished.</summary>
        public event Action SpinFinished;

        private Coroutine spin;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            transform.rotation = Quaternion.Euler(0f, 0f, RestAngle.Value);
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>The angle (degrees) that makes the can's top point from its position toward a world point.</summary>
        public float AngleToward(Vector2 worldPoint)
        {
            Vector2 d = worldPoint - (Vector2)transform.position;
            return Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg;
        }

        /// <summary>Server only. Starts a spin that ends with the can pointing at targetAngle.</summary>
        public void ServerSpinTo(float targetAngle)
        {
            if (!IsServer || IsSpinning) return;

            float start = RestAngle.Value;
            float delta = Mathf.Repeat(targetAngle - start, 360f);
            float total = extraTurns * 360f + delta;
            double startTime = NetworkManager.ServerTime.Time + 0.25;

            IsSpinning = true;
            RestAngle.Value = Mathf.Repeat(start + total, 360f);
            SpinRpc(start, total, spinDuration, startTime);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SpinRpc(float startAngle, float totalRotation, float duration, double startTime)
        {
            if (spin != null) StopCoroutine(spin);
            spin = StartCoroutine(Animate(startAngle, totalRotation, duration, startTime));
        }

        private IEnumerator Animate(float startAngle, float totalRotation, float duration, double startTime)
        {
            IsSpinning = true;

            while (NetworkManager != null && NetworkManager.IsListening && NetworkManager.ServerTime.Time < startTime)
                yield return null;

            while (NetworkManager != null && NetworkManager.IsListening)
            {
                double elapsed = NetworkManager.ServerTime.Time - startTime;
                if (elapsed >= duration) break;

                float t = (float)(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f); // fast at first, slowing down to a stop
                transform.rotation = Quaternion.Euler(0f, 0f, startAngle + totalRotation * eased);
                yield return null;
            }

            transform.rotation = Quaternion.Euler(0f, 0f, startAngle + totalRotation);
            IsSpinning = false;
            spin = null;
            SpinFinished?.Invoke();
        }
    }
}
