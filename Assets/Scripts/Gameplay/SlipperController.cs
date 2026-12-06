using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace TumbagPreso.Gameplay
{
    public enum SlipperState
    {
        Held = 0,
        Flying = 1,
        Resting = 2
    }

    /// <summary>
    /// A runner's slipper. Held = hidden with its runner, Flying = 2D projectile (Rigidbody2D simulated by the server and
    /// replicated by NetworkTransform), Resting = thrown and finished. Only the server detects hits (once per throw).
    /// PHASE 5 TEST AID: a finished slipper returns to its thrower after a short delay; Phase 6 replaces this with the
    /// real pickup rules (leave the line, 30 second countdown, Taya retrieval).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class SlipperController : NetworkBehaviour
    {
        public NetworkVariable<SlipperState> State = new NetworkVariable<SlipperState>(SlipperState.Held);

        /// <summary>Player number (1-10) of the runner this slipper belongs to.</summary>
        public NetworkVariable<int> ThrowerNumber = new NetworkVariable<int>(0);

        [SerializeField] private float restSpeed = 0.15f;
        [SerializeField] private float restSeconds = 0.4f;
        [SerializeField] private float maxFlightSeconds = 8f;
        [SerializeField] private bool autoReturnForTesting = true;
        [SerializeField] private float testReturnDelay = 2f;

        private Rigidbody2D body;
        private Collider2D hitCollider;
        private SpriteRenderer render;
        private PlayerController thrower;
        private bool hitRegistered;
        private float throwTime;
        private float restTimer;
        private float returnAt;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            hitCollider = GetComponent<Collider2D>();
            render = GetComponent<SpriteRenderer>();
        }

        public override void OnNetworkSpawn()
        {
            State.OnValueChanged += OnStateChanged;
            ApplyState(State.Value);
        }

        public override void OnNetworkDespawn()
        {
            State.OnValueChanged -= OnStateChanged;
        }

        private void OnStateChanged(SlipperState previous, SlipperState current)
        {
            ApplyState(current);
        }

        private void ApplyState(SlipperState state)
        {
            bool visible = state != SlipperState.Held;
            if (render != null) render.enabled = visible;
            if (hitCollider != null) hitCollider.enabled = visible;
        }

        // ---------------- Server control ----------------

        /// <summary>Server only. Puts the slipper back in the runner's hands (hidden, no physics).</summary>
        public void ServerAttachTo(PlayerController holder)
        {
            if (!IsServer || holder == null) return;

            thrower = holder;
            ThrowerNumber.Value = holder.PlayerNumber.Value;
            State.Value = SlipperState.Held;

            body.bodyType = RigidbodyType2D.Kinematic;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            MoveTo(holder.transform.position, 0f);
        }

        /// <summary>Server only. Launches the slipper as a 2D projectile from the thrower in the given direction.</summary>
        public void ServerLaunch(Vector2 origin, Vector2 direction, float speed, PlayerController by)
        {
            if (!IsServer) return;

            thrower = by;
            ThrowerNumber.Value = by.PlayerNumber.Value;
            hitRegistered = false;
            throwTime = Time.time;
            restTimer = 0f;

            Vector2 start = origin + direction * 0.7f;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

            body.bodyType = RigidbodyType2D.Dynamic;
            MoveTo(start, angle);
            body.linearVelocity = direction * speed;
            body.angularVelocity = 540f;
            State.Value = SlipperState.Flying;
        }

        private void MoveTo(Vector2 position, float angle)
        {
            body.position = position;
            body.rotation = angle;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
            var nt = GetComponent<NetworkTransform>();
            if (nt != null) nt.Teleport(position, transform.rotation, transform.localScale);
        }

        private void FixedUpdate()
        {
            if (!IsServer || !IsSpawned) return;

            switch (State.Value)
            {
                case SlipperState.Flying:
                    if (body.linearVelocity.magnitude < restSpeed) restTimer += Time.fixedDeltaTime;
                    else restTimer = 0f;
                    if (restTimer >= restSeconds || Time.time - throwTime > maxFlightSeconds) Finish();
                    break;

                case SlipperState.Resting:
                    if (autoReturnForTesting && thrower != null && Time.time >= returnAt) ReturnToThrower();
                    break;
            }
        }

        private void Finish()
        {
            State.Value = SlipperState.Resting;
            returnAt = Time.time + testReturnDelay;
        }

        private void ReturnToThrower()
        {
            ThrowingSystem system = thrower.GetComponent<ThrowingSystem>();
            if (system != null && system.IsSpawned) system.ServerGiveSlipper(this);
        }

        private void OnCollisionEnter2D(Collision2D other)
        {
            if (!IsServer || State.Value != SlipperState.Flying || hitRegistered) return;

            CanController can = other.collider.GetComponentInParent<CanController>();
            if (can == null) return;

            // The server validates the hit; each throw can score only once.
            if (can.ServerRegisterHit(thrower))
            {
                hitRegistered = true;
                Finish();
            }
        }
    }
}
