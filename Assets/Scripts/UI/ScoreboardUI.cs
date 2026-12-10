using System;
using System.Linq;
using TMPro;
using TumbagPreso.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace TumbagPreso.UI
{
    [Serializable]
    public class ScoreRow
    {
        public GameObject root;
        public Image swatch;
        public TMP_Text nameText;
        public TMP_Text pointsText;
        public TMP_Text coinsText;
    }

    /// <summary>
    /// Live scoreboard: every player with points (the Taya shows tags) and total coins, best score first.
    /// Read from synchronized player data, so all peers show the same table.
    /// </summary>
    public class ScoreboardUI : MonoBehaviour
    {
        [SerializeField] private ScoreRow[] rows;

        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        private static readonly Color Dim = new Color(0.55f, 0.58f, 0.65f);
        private float nextRefresh;

        private void OnEnable()
        {
            nextRefresh = 0f;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.2f;

            var ordered = PlayerController.All
                .Where(p => p.PlayerNumber.Value > 0)
                .OrderByDescending(p => p.Points.Value)
                .ThenBy(p => p.PlayerNumber.Value)
                .ToList();

            for (int i = 0; i < rows.Length; i++)
            {
                ScoreRow row = rows[i];
                if (i >= ordered.Count)
                {
                    row.root.SetActive(false);
                    continue;
                }

                PlayerController p = ordered[i];
                int number = p.PlayerNumber.Value;
                bool taya = p.Role.Value == PlayerRole.Taya;
                bool isOut = p.IsEliminated.Value;

                string label = "Player " + number;
                if (taya) label += " [TAYA]";
                if (p.IsLocalPlayer) label += " (YOU)";
                if (isOut) label += " OUT";

                row.root.SetActive(true);
                row.swatch.color = taya ? PlayerController.TayaColor : PlayerController.GetColor(number);
                row.nameText.text = label;
                row.nameText.color = isOut ? Dim : (p.IsLocalPlayer ? Gold : Color.white);
                row.pointsText.text = taya ? p.TagEliminations.Value + " TAGS" : p.Points.Value.ToString();
                row.pointsText.color = isOut ? Dim : Color.white;
                row.coinsText.text = p.Coins.Value.ToString();
                row.coinsText.color = isOut ? Dim : Gold;
            }
        }
    }
}
