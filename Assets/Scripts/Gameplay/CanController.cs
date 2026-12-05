using TumbagPreso.Configuration;
using Unity.Netcode;
using UnityEngine;

namespace TumbagPreso.Gameplay
{
    /// <summary>
    /// A can on the arena. The type (Normal / Gold / Diamond) is server-controlled and synchronized,
    /// and drives the color and point value taken from GameSettings.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class CanController : NetworkBehaviour
    {
        [SerializeField] private GameSettings settings;
        [SerializeField] private CanType defaultType = CanType.Normal;

        public NetworkVariable<CanType> Type = new NetworkVariable<CanType>(CanType.Normal);

        private SpriteRenderer render;

        /// <summary>The synchronized type once spawned; the configured default type before that.</summary>
        public CanType CurrentType
        {
            get { return IsSpawned ? Type.Value : defaultType; }
        }

        public int Points
        {
            get { return settings != null ? settings.GetCan(CurrentType).points : 0; }
        }

        public string DisplayName
        {
            get { return settings != null ? settings.GetCan(CurrentType).displayName : CurrentType.ToString(); }
        }

        private void Awake()
        {
            render = GetComponent<SpriteRenderer>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) Type.Value = defaultType;
            Type.OnValueChanged += OnTypeChanged;
            ApplyVisuals(Type.Value);
        }

        public override void OnNetworkDespawn()
        {
            Type.OnValueChanged -= OnTypeChanged;
        }

        /// <summary>Server only. Changes the can type for everyone.</summary>
        public void ServerSetType(CanType newType)
        {
            if (!IsServer) return;
            Type.Value = newType;
        }

        private void OnTypeChanged(CanType previous, CanType current)
        {
            ApplyVisuals(current);
        }

        private void ApplyVisuals(CanType type)
        {
            if (render == null) render = GetComponent<SpriteRenderer>();
            if (render != null && settings != null) render.color = settings.GetCan(type).color;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            ApplyVisuals(defaultType);
        }
#endif
    }
}
