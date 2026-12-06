using TMPro;
using TumbagPreso.Gameplay;
using UnityEngine;

namespace TumbagPreso.UI
{
    /// <summary>
    /// Big banner at the top of the screen. Shows server announcements (for example PLAYER X IS THE TAYA!)
    /// and, in the arena, tells the local player their own role when they arrive.
    /// </summary>
    public class AnnouncementUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text text;
        [SerializeField] private bool announceLocalRole;

        private GameManager subscribed;
        private float hideAt;
        private bool roleShown;
        private float roleSearchEndsAt;

        private void Awake()
        {
            panel.SetActive(false);
            roleSearchEndsAt = Time.unscaledTime + 10f;
        }

        private void OnDestroy()
        {
            if (subscribed != null) subscribed.Announcement -= Show;
        }

        public void Show(string message, float seconds)
        {
            text.text = message;
            panel.SetActive(true);
            hideAt = Time.unscaledTime + seconds;
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm != subscribed)
            {
                if (subscribed != null) subscribed.Announcement -= Show;
                subscribed = gm;
                if (subscribed != null) subscribed.Announcement += Show;
            }

            if (panel.activeSelf && Time.unscaledTime > hideAt) panel.SetActive(false);

            if (announceLocalRole && !roleShown && Time.unscaledTime < roleSearchEndsAt) TryShowLocalRole();
        }

        private void TryShowLocalRole()
        {
            foreach (PlayerController p in PlayerController.All)
            {
                if (!p.IsLocalPlayer || p.Role.Value == PlayerRole.None) continue;
                roleShown = true;
                Show(p.Role.Value == PlayerRole.Taya ? "YOU ARE THE TAYA!" : "YOU ARE A RUNNER!", 4f);
                return;
            }
        }
    }
}
