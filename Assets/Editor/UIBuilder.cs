using TMPro;
using TumbagPreso.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TumbagPreso.EditorTools
{
    /// <summary>Builds Canvas + TextMeshPro UI objects (lobby screen).</summary>
    public static class UIBuilder
    {
        private static readonly Color PanelColor = new Color(0.04f, 0.06f, 0.10f, 0.85f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f, 1f);
        private static readonly Color Soft = new Color(0.75f, 0.80f, 0.90f, 1f);

        public static LobbyUI BuildLobbyUI()
        {
            // EventSystem (new Input System)
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            var module = esGo.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();

            // Canvas
            var canvasGo = new GameObject("LobbyCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)canvasGo.transform;

            Vector2 topC = new Vector2(0.5f, 1f);
            Vector2 botC = new Vector2(0.5f, 0f);
            Vector2 botL = new Vector2(0f, 0f);
            Vector2 botR = new Vector2(1f, 0f);
            Vector2 midL = new Vector2(0f, 0.5f);
            Vector2 midR = new Vector2(1f, 0.5f);

            // Title
            AddText(NewRect("Title", root, topC, topC, new Vector2(0f, -25f), new Vector2(1000f, 120f)),
                "TUMBAG PRESO", 96f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            AddText(NewRect("Subtitle", root, topC, topC, new Vector2(0f, -140f), new Vector2(600f, 50f)),
                "LOBBY", 38f, Soft, TextAlignmentOptions.Center, FontStyles.Bold);

            // ---------- Connection panel (left) ----------
            var connRt = NewRect("ConnectionPanel", root, midL, midL, new Vector2(30f, 0f), new Vector2(440f, 520f));
            AddImage(connRt, PanelColor);
            AddText(NewRect("Header", connRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -15f), new Vector2(400f, 60f)),
                "CONNECT", 44f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            AddText(NewRect("AddressLabel", connRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(400f, 40f)),
                "Host address (for JOIN):", 28f, Soft, TextAlignmentOptions.MidlineLeft);
            TMP_InputField addressInput = NewInput("AddressInput", connRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -135f), new Vector2(400f, 64f), "127.0.0.1");
            Button hostButton = NewButton("HostButton", connRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -235f), new Vector2(400f, 84f), "HOST GAME", new Color(0.18f, 0.60f, 0.30f, 1f), 40f);
            Button joinButton = NewButton("JoinButton", connRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -335f), new Vector2(400f, 84f), "JOIN GAME", new Color(0.20f, 0.45f, 0.85f, 1f), 40f);
            AddText(NewRect("Help", connRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -435f), new Vector2(400f, 75f)),
                "One player hosts. The other 9 type the host address and press JOIN GAME.", 22f, Soft, TextAlignmentOptions.TopLeft);

            // ---------- Player list panel (right) ----------
            var listRt = NewRect("PlayerListPanel", root, midR, midR, new Vector2(-30f, 0f), new Vector2(480f, 780f));
            AddImage(listRt, PanelColor);
            AddText(NewRect("Header", listRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(440f, 60f)),
                "PLAYERS", 44f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            TextMeshProUGUI countText = AddText(NewRect("CountText", listRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(440f, 44f)),
                "Connected: 0/10", 32f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

            var swatches = new Image[10];
            var rowTexts = new TMP_Text[10];
            for (int i = 0; i < 10; i++)
            {
                var row = NewRect("Row_" + (i + 1), listRt, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(20f, -130f - i * 58f), new Vector2(440f, 52f));
                AddImage(row, new Color(1f, 1f, 1f, 0.06f));

                var sw = NewRect("Swatch", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(34f, 34f));
                swatches[i] = AddImage(sw, new Color(0.3f, 0.32f, 0.38f, 1f));

                var tx = NewRect("Label", row, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                Stretch(tx, 60f, 0f, 10f, 0f);
                rowTexts[i] = AddText(tx, "Slot " + (i + 1) + "  (empty)", 30f, Soft, TextAlignmentOptions.MidlineLeft);
            }

            // ---------- Bottom area ----------
            TextMeshProUGUI statusText = AddText(NewRect("StatusText", root, botL, botL, new Vector2(30f, 20f), new Vector2(1000f, 44f)),
                "Status: Offline", 30f, Soft, TextAlignmentOptions.MidlineLeft);
            Button startButton = NewButton("StartButton", root, botC, botC, new Vector2(0f, 40f), new Vector2(460f, 84f),
                "START GAME", new Color(0.85f, 0.45f, 0.10f, 1f), 44f);
            TextMeshProUGUI hintText = AddText(NewRect("HintText", root, botC, botC, new Vector2(0f, 130f), new Vector2(1100f, 50f)),
                "Host a game, or enter the host address and join.", 32f, Color.white, TextAlignmentOptions.Center);
            TextMeshProUGUI notificationText = AddText(NewRect("NotificationText", root, botC, botC, new Vector2(0f, 185f), new Vector2(1500f, 50f)),
                string.Empty, 32f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Button leaveButton = NewButton("LeaveButton", root, botR, botR, new Vector2(-30f, 30f), new Vector2(300f, 70f),
                "LEAVE LOBBY", new Color(0.65f, 0.18f, 0.18f, 1f), 32f);

            // ---------- Wire LobbyUI ----------
            var ui = canvasGo.AddComponent<LobbyUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("connectionPanel").objectReferenceValue = connRt.gameObject;
            so.FindProperty("addressInput").objectReferenceValue = addressInput;
            so.FindProperty("hostButton").objectReferenceValue = hostButton;
            so.FindProperty("joinButton").objectReferenceValue = joinButton;
            so.FindProperty("countText").objectReferenceValue = countText;
            so.FindProperty("statusText").objectReferenceValue = statusText;
            so.FindProperty("hintText").objectReferenceValue = hintText;
            so.FindProperty("notificationText").objectReferenceValue = notificationText;
            so.FindProperty("startButton").objectReferenceValue = startButton;
            so.FindProperty("leaveButton").objectReferenceValue = leaveButton;

            var swProp = so.FindProperty("rowSwatches");
            swProp.arraySize = 10;
            var txProp = so.FindProperty("rowTexts");
            txProp.arraySize = 10;
            for (int i = 0; i < 10; i++)
            {
                swProp.GetArrayElementAtIndex(i).objectReferenceValue = swatches[i];
                txProp.GetArrayElementAtIndex(i).objectReferenceValue = rowTexts[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return ui;
        }

        public static AnnouncementUI BuildAnnouncement(Transform parent, bool announceLocalRole)
        {
            var holder = new GameObject("Announcement", typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            Stretch((RectTransform)holder.transform, 0f, 0f, 0f, 0f);

            Vector2 topC = new Vector2(0.5f, 1f);
            var panel = NewRect("AnnouncementPanel", (RectTransform)holder.transform, topC, topC, new Vector2(0f, -15f), new Vector2(1500f, 150f));
            AddImage(panel, new Color(0.03f, 0.04f, 0.07f, 0.94f)).raycastTarget = false;

            var textRt = NewRect("AnnouncementText", panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(textRt, 20f, 10f, 20f, 10f);
            TextMeshProUGUI text = AddText(textRt, string.Empty, 76f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            text.enableAutoSizing = true;
            text.fontSizeMin = 36f;
            text.fontSizeMax = 76f;

            var ui = holder.AddComponent<AnnouncementUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("panel").objectReferenceValue = panel.gameObject;
            so.FindProperty("text").objectReferenceValue = text;
            so.FindProperty("announceLocalRole").boolValue = announceLocalRole;
            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
            return ui;
        }

        public static GameObject BuildArenaCanvas()
        {
            var canvasGo = new GameObject("ArenaCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            BuildAnnouncement(canvasGo.transform, true);
            return canvasGo;
        }

        public static GameUI BuildGameHud(Transform parent)
        {
            var holder = new GameObject("GameHud", typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            var holderRt = (RectTransform)holder.transform;
            Stretch(holderRt, 0f, 0f, 0f, 0f);

            Vector2 botL = new Vector2(0f, 0f);
            Vector2 botC = new Vector2(0.5f, 0f);

            TextMeshProUGUI stats = AddText(NewRect("StatsText", holderRt, botL, botL, new Vector2(30f, 25f), new Vector2(1300f, 50f)),
                string.Empty, 36f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            TextMeshProUGUI aim = AddText(NewRect("AimText", holderRt, botC, botC, new Vector2(0f, 130f), new Vector2(900f, 90f)),
                string.Empty, 64f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            TextMeshProUGUI hint = AddText(NewRect("HintText", holderRt, botC, botC, new Vector2(0f, 75f), new Vector2(1500f, 50f)),
                string.Empty, 32f, Soft, TextAlignmentOptions.Center);

            var ui = holder.AddComponent<GameUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("statsText").objectReferenceValue = stats;
            so.FindProperty("aimText").objectReferenceValue = aim;
            so.FindProperty("hintText").objectReferenceValue = hint;
            so.ApplyModifiedPropertiesWithoutUndo();
            return ui;
        }

        public static void AddTimerToHud(GameUI ui)
        {
            var so = new SerializedObject(ui);
            if (so.FindProperty("timerText").objectReferenceValue != null) return;

            Vector2 topR = new Vector2(1f, 1f);
            TextMeshProUGUI timer = AddText(NewRect("TimerText", (RectTransform)ui.transform, topR, topR, new Vector2(-30f, -175f), new Vector2(520f, 90f)),
                string.Empty, 64f, Color.white, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            so.FindProperty("timerText").objectReferenceValue = timer;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- helpers ----------------

        private static RectTransform NewRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static void Stretch(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static Image AddImage(RectTransform rt, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static TextMeshProUGUI AddText(RectTransform rt, string text, float size, Color color, TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
        {
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            return t;
        }

        private static Button NewButton(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, string label, Color color, float fontSize)
        {
            var rt = NewRect(name, parent, anchor, pivot, pos, size);
            var img = AddImage(rt, color);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
            colors.selectedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            colors.disabledColor = new Color(0.40f, 0.40f, 0.40f, 1f);
            btn.colors = colors;

            var lr = NewRect("Label", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(lr, 0f, 0f, 0f, 0f);
            AddText(lr, label, fontSize, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            return btn;
        }

        private static TMP_InputField NewInput(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, string defaultText)
        {
            var rt = NewRect(name, parent, anchor, pivot, pos, size);
            var bg = AddImage(rt, new Color(1f, 1f, 1f, 0.14f));
            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;

            var area = NewRect("Text Area", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(area, 14f, 6f, 14f, 6f);
            area.gameObject.AddComponent<RectMask2D>();

            var ph = NewRect("Placeholder", area, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(ph, 0f, 0f, 0f, 0f);
            var phText = AddText(ph, "Enter host IP...", 30f, new Color(1f, 1f, 1f, 0.4f), TextAlignmentOptions.MidlineLeft, FontStyles.Italic);

            var tx = NewRect("Text", area, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(tx, 0f, 0f, 0f, 0f);
            var txText = AddText(tx, string.Empty, 30f, Color.white, TextAlignmentOptions.MidlineLeft);

            input.textViewport = area;
            input.textComponent = txText;
            input.placeholder = phText;
            input.text = defaultText;
            return input;
        }
    }
}
