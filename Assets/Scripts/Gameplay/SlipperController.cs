using System.Collections.Generic;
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
    /// A runner's slipper. Held = hidden in somebody's hands (its runner or the Taya), Flying = 2D projectile simulated
    /// by the server and replicated by NetworkTransform, Resting = lying on the field where it can be picked up.
    /// Only the server detects hits (once per throw) and decides what happens when a throw ends.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class SlipperController : NetworkBehaviour
    {
        /// <summary>Every spawned slipper on this peer.</summary>
        public static readonly List<SlipperController> All = new List<SlipperController>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
        }

        public NetworkVariable<SlipperState> State = new NetworkVariable<SlipperState>(SlipperState.Held);

        /// <summary>Player number (1-10) of the runner this slipper belongs to.</summary>
        public NetworkVariable<int> ThrowerNumber = new NetworkVariable<int>(0);

        [SerializeField] private float restSpeed = 0.15f;
        [SerializeField] private float restSeconds = 0.4f;
        [SerializeField] private float maxFlightSeconds = 8f;

        private Rigidbody2D body;
        private Collider2D hitCollider;
        private SpriteRenderer render;
        private PlayerController owner;   // the runner this slipper belongs to
        private PlayerController holder;  // whoever holds it right now (the runner or the Taya)
        private bool hitRegistered;
        private float throwTime;
        private float restTimer;

        public PlayerController Owner { get { return owner; } }
        public PlayerController Holder { get { return holder; } }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            hitCollider = GetComponent<Collider2D>();
            render = GetComponent<SpriteRenderer>();
        }

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) All.Add(this);
            State.OnValueChanged += OnStateChanged;
            ApplyState(State.Value);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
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

        /// <summary>Server only. Puts the slipper in somebody's hands (hidden, no physics). The first runner to hold it becomes its owner.</summary>
        public void ServerAttachTo(PlayerController newHolder)
        {
            if (!IsServer || newHolder == null) return;

            if (owner == null && newHolder.Role.Value == PlayerRole.Runner)
            {
                owner = newHolder;
                ThrowerNumber.Value = newHolder.PlayerNumber.Value;
            }

            holder = newHolder;
            State.Value = SlipperState.Held;

            body.bodyType = RigidbodyType2D.Kinematic;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            MoveTo(newHolder.transform.position, 0f);
        }

        /// <summary>Server only. Launches the slipper as a 2D projectile from the thrower in the given direction.</summary>
        public void ServerLaunch(Vector2 origin, Vector2 direction, float speed, PlayerController by)
        {
            if (!IsServer) return;

            owner = by;
            holder = null;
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

        /// <summary>Server only. The round is over: stop the slipper where it is (no pickup countdown is started).</summary>
        public void ServerFreeze()
        {
            if (!IsServer) return;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            if (State.Value == SlipperState.Flying) State.Value = SlipperState.Resting;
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
            if (!IsServer || !IsSpawned || State.Value != SlipperState.Flying) return;

            if (body.linearVelocity.magnitude < restSpeed) restTimer += Time.fixedDeltaTime;
            else restTimer = 0f;

            if (restTimer >= restSeconds || Time.time - throwTime > maxFlightSeconds) Finish(false);
        }

        /// <summary>The throw is over. A miss starts the runner's pickup countdown; a hit does not.</summary>
        private void Finish(bool hitTheCan)
        {
            State.Value = SlipperState.Resting;
            if (hitTheCan || owner == null) return;

            PickupSystem pickup = owner.GetComponent<PickupSystem>();
            if (pickup != null) pickup.ServerStartPickupCountdown();
        }

        private void OnCollisionEnter2D(Collision2D other)
        {
            if (!IsServer || State.Value != SlipperState.Flying || hitRegistered) return;

            CanController can = other.collider.GetComponentInParent<CanController>();
            if (can == null) return;

            // The server validates the hit; each throw can score only once.
            if (can.ServerRegisterHit(owner))
            {
                hitRegistered = true;
                Finish(true);
            }
        }
    }
}
