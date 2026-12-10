using TMPro;
using TumbagPreso.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TumbagPreso.EditorTools
{
    /// <summary>
    /// Phase 9: builds the complete arena UI with Canvas + TextMeshPro: round timer, role indicator, runners left,
    /// can type, Taya status, aiming and pickup countdowns, scoreboard, personal stats, and the results screen with
    /// PLAY AGAIN / RETURN TO LOBBY. (The lobby UI with player list and START GAME is built by UIBuilder.)
    /// </summary>
    public static class Phase9Builder
    {
        private static readonly Color PanelColor = new Color(0.04f, 0.06f, 0.10f, 0.85f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f, 1f);
        private static readonly Color Soft = new Color(0.75f, 0.80f, 0.90f, 1f);
        private static readonly Color Warn = new Color(1f, 0.55f, 0.2f, 1f);

        private static readonly Vector2 TopL = new Vector2(0f, 1f);
        private static readonly Vector2 TopR = new Vector2(1f, 1f);
        private static readonly Vector2 TopC = new Vector2(0.5f, 1f);
        private static readonly Vector2 BotL = new Vector2(0f, 0f);
        private static readonly Vector2 BotC = new Vector2(0.5f, 0f);
        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 MidL = new Vector2(0f, 0.5f);

        [MenuItem("TumbagPreso/Phase 9/Build Game UI")]
        public static void Build()
        {
            var arena = EditorSceneManager.OpenScene(ArenaBuilder.ArenaScenePath, OpenSceneMode.Single);

            GameObject canvasGo = GameObject.Find("ArenaCanvas");
            if (canvasGo == null) canvasGo = UIBuilder.BuildArenaCanvas();
            if (canvasGo.GetComponent<GraphicRaycaster>() == null) canvasGo.AddComponent<GraphicRaycaster>();

            Remove(canvasGo.transform, "GameHud");
            Remove(canvasGo.transform, "ResultsScreen");

            BuildGameHud(canvasGo.transform);
            BuildResults(canvasGo.transform);

            Transform announcement = canvasGo.transform.Find("Announcement");
            if (announcement != null) announcement.SetAsLastSibling();

            EnsureEventSystem();

            EditorSceneManager.MarkSceneDirty(arena);
            EditorSceneManager.SaveScene(arena);
            AssetDatabase.SaveAssets();
            Debug.Log("[TumbagPreso] Phase 9 UI built (HUD, scoreboard, results screen).");
        }

        // ---------------- In-round HUD ----------------

        public static GameUI BuildGameHud(Transform parent)
        {
            var holder = new GameObject("GameHud", typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            Stretch((RectTransform)holder.transform, 0f, 0f, 0f, 0f);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(holder.transform, false);
            var content = (RectTransform)contentGo.transform;
            Stretch(content, 0f, 0f, 0f, 0f);

            // Role indicator
            var roleRt = NewRect("RolePanel", content, TopL, TopL, new Vector2(30f, -175f), new Vector2(380f, 80f));
            Image roleImg = AddImage(roleRt, PanelColor);
            TextMeshProUGUI roleText = AddFill("Text", roleRt, "YOU ARE A RUNNER", 34f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, 12f);

            // Remaining runners
            var runRt = NewRect("RunnersLeftPanel", content, TopL, TopL, new Vector2(30f, -265f), new Vector2(380f, 64f));
            AddImage(runRt, PanelColor);
            TextMeshProUGUI runText = AddFill("Text", runRt, "RUNNERS LEFT: 9 / 9", 30f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, 12f);

            // Can type indicator
            var canRt = NewRect("CanTypePanel", content, TopL, TopL, new Vector2(30f, -339f), new Vector2(380f, 92f));
            AddImage(canRt, PanelColor);
            var swatchRt = NewRect("CanSwatch", canRt, MidL, MidL, new Vector2(16f, 0f), new Vector2(56f, 56f));
            Image canSwatch = AddImage(swatchRt, new Color(0.62f, 0.62f, 0.65f, 1f));
            var canTextRt = NewRect("Text", canRt, Mid, Mid, Vector2.zero, Vector2.zero);
            Stretch(canTextRt, 88f, 6f, 10f, 6f);
            TextMeshProUGUI canText = AddText(canTextRt, "NORMAL CAN\n25 POINTS PER HIT", 26f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);

            // Taya status
            var tayaRt = NewRect("TayaStatusPanel", content, TopL, TopL, new Vector2(30f, -441f), new Vector2(380f, 130f));
            AddImage(tayaRt, PanelColor);
            TextMeshProUGUI tayaText = AddFill("Text", tayaRt, "TAYA: PLAYER 1\nNO SLIPPER\nTAGS: 0", 28f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, 18f);

            // Game timer
            var timerRt = NewRect("TimerPanel", content, TopR, TopR, new Vector2(-30f, -175f), new Vector2(380f, 84f));
            AddImage(timerRt, PanelColor);
            TextMeshProUGUI timerText = AddFill("TimerText", timerRt, "TIME 10:00", 56f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold, 10f);

            // Scoreboard
            ScoreboardUI scoreboard = BuildScoreboard(content);

            // Bottom: stats, hint, aiming countdown, pickup countdown
            TextMeshProUGUI stats = AddText(NewRect("StatsText", content, BotL, BotL, new Vector2(30f, 25f), new Vector2(1500f, 50f)),
                string.Empty, 34f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            TextMeshProUGUI hint = AddText(NewRect("HintText", content, BotC, BotC, new Vector2(0f, 75f), new Vector2(1500f, 50f)),
                string.Empty, 30f, Soft, TextAlignmentOptions.Center);

            var aimRt = NewRect("AimPanel", content, BotC, BotC, new Vector2(0f, 150f), new Vector2(560f, 100f));
            AddImage(aimRt, PanelColor);
            TextMeshProUGUI aimText = AddFill("AimText", aimRt, "AIM TIME: 5.0", 60f, Gold, TextAlignmentOptions.Center, FontStyles.Bold, 10f);

            var pickRt = NewRect("PickupPanel", content, BotC, BotC, new Vector2(0f, 150f), new Vector2(980f, 100f));
            AddImage(pickRt, PanelColor);
            TextMeshProUGUI pickText = AddFill("PickupText", pickRt, "PICK UP YOUR SLIPPER: 30", 52f, Warn, TextAlignmentOptions.Center, FontStyles.Bold, 10f);

            // Wire GameUI
            var ui = holder.AddComponent<GameUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("hudRoot").objectReferenceValue = contentGo;
            so.FindProperty("rolePanel").objectReferenceValue = roleImg;
            so.FindProperty("roleText").objectReferenceValue = roleText;
            so.FindProperty("runnersLeftText").objectReferenceValue = runText;
            so.FindProperty("canSwatch").objectReferenceValue = canSwatch;
            so.FindProperty("canText").objectReferenceValue = canText;
            so.FindProperty("tayaStatusText").objectReferenceValue = tayaText;
            so.FindProperty("timerText").objectReferenceValue = timerText;
            so.FindProperty("aimPanel").objectReferenceValue = aimRt.gameObject;
            so.FindProperty("aimText").objectReferenceValue = aimText;
            so.FindProperty("pickupPanel").objectReferenceValue = pickRt.gameObject;
            so.FindProperty("pickupText").objectReferenceValue = pickText;
            so.FindProperty("statsText").objectReferenceValue = stats;
            so.FindProperty("hintText").objectReferenceValue = hint;
            so.ApplyModifiedPropertiesWithoutUndo();

            aimRt.gameObject.SetActive(false);
            pickRt.gameObject.SetActive(false);
            contentGo.SetActive(false); // GameUI shows it while a round is running
            return ui;
        }

        private static ScoreboardUI BuildScoreboard(RectTransform content)
        {
            var sbRt = NewRect("Scoreboard", content, TopR, TopR, new Vector2(-30f, -269f), new Vector2(500f, 560f));
            AddImage(sbRt, PanelColor);
            AddText(NewRect("Header", sbRt, TopC, TopC, new Vector2(0f, -8f), new Vector2(480f, 46f)),
                "SCOREBOARD", 36f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            AddText(NewRect("ColPlayer", sbRt, TopL, TopL, new Vector2(54f, -58f), new Vector2(220f, 30f)), "PLAYER", 20f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            AddText(NewRect("ColPoints", sbRt, TopL, TopL, new Vector2(280f, -58f), new Vector2(110f, 30f)), "POINTS", 20f, Soft, TextAlignmentOptions.Center, FontStyles.Bold);
            AddText(NewRect("ColCoins", sbRt, TopL, TopL, new Vector2(395f, -58f), new Vector2(85f, 30f)), "COINS", 20f, Soft, TextAlignmentOptions.Center, FontStyles.Bold);

            var rowRoots = new GameObject[10];
            var swatches = new Image[10];
            var names = new TMP_Text[10];
            var points = new TMP_Text[10];
            var coins = new TMP_Text[10];

            for (int i = 0; i < 10; i++)
            {
                var rowRt = NewRect("Row_" + (i + 1), sbRt, TopL, TopL, new Vector2(10f, -92f - i * 46f), new Vector2(480f, 42f));
                AddImage(rowRt, new Color(1f, 1f, 1f, 0.06f));
                rowRoots[i] = rowRt.gameObject;

                swatches[i] = AddImage(NewRect("Swatch", rowRt, MidL, MidL, new Vector2(8f, 0f), new Vector2(26f, 26f)), Color.gray);

                var nameText = AddText(NewRect("Name", rowRt, MidL, MidL, new Vector2(44f, 0f), new Vector2(225f, 42f)),
                    string.Empty, 24f, Color.white, TextAlignmentOptions.MidlineLeft);
                nameText.enableAutoSizing = true;
                nameText.fontSizeMax = 24f;
                nameText.fontSizeMin = 14f;
                names[i] = nameText;

                points[i] = AddText(NewRect("Points", rowRt, MidL, MidL, new Vector2(270f, 0f), new Vector2(110f, 42f)),
                    string.Empty, 24f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                coins[i] = AddText(NewRect("Coins", rowRt, MidL, MidL, new Vector2(385f, 0f), new Vector2(85f, 42f)),
                    string.Empty, 24f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            }

            var sb = sbRt.gameObject.AddComponent<ScoreboardUI>();
            var so = new SerializedObject(sb);
            var rowsProp = so.FindProperty("rows");
            rowsProp.arraySize = 10;
            for (int i = 0; i < 10; i++)
            {
                var e = rowsProp.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("root").objectReferenceValue = rowRoots[i];
                e.FindPropertyRelative("swatch").objectReferenceValue = swatches[i];
                e.FindPropertyRelative("nameText").objectReferenceValue = names[i];
                e.FindPropertyRelative("pointsText").objectReferenceValue = points[i];
                e.FindPropertyRelative("coinsText").objectReferenceValue = coins[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return sb;
        }

        // ---------------- Results screen ----------------

        public static ResultsUI BuildResults(Transform parent)
        {
            var holder = new GameObject("ResultsScreen", typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            Stretch((RectTransform)holder.transform, 0f, 0f, 0f, 0f);

            var dimRt = NewRect("ResultsPanel", holder.transform, Mid, Mid, Vector2.zero, Vector2.zero);
            Stretch(dimRt, 0f, 0f, 0f, 0f);
            AddImage(dimRt, new Color(0f, 0f, 0f, 0.6f)); // also blocks clicks on anything behind the screen

            var card = NewRect("Card", dimRt, Mid, Mid, new Vector2(0f, -80f), new Vector2(1200f, 820f));
            AddImage(card, new Color(0.05f, 0.07f, 0.12f, 0.97f));

            TextMeshProUGUI title = AddText(NewRect("Title", card, TopC, TopC, new Vector2(0f, -20f), new Vector2(1100f, 90f)),
                "RUNNERS WIN!", 76f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            TextMeshProUGUI personal = AddText(NewRect("PersonalResult", card, TopC, TopC, new Vector2(0f, -112f), new Vector2(1100f, 70f)),
                "YOU WIN!", 56f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            TextMeshProUGUI reason = AddText(NewRect("Reason", card, TopC, TopC, new Vector2(0f, -186f), new Vector2(1100f, 40f)),
                "TIME IS UP", 30f, Soft, TextAlignmentOptions.Center);
            TextMeshProUGUI summary = AddText(NewRect("Summary", card, TopC, TopC, new Vector2(0f, -228f), new Vector2(1100f, 44f)),
                string.Empty, 32f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);

            // Table header
            var headerRt = NewRect("TableHeader", card, TopL, TopL, new Vector2(40f, -286f), new Vector2(1120f, 34f));
            Cell(headerRt, "H_Player", 50f, 330f, 34f, "PLAYER", 22f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            Cell(headerRt, "H_Result", 390f, 170f, 34f, "RESULT", 22f, Soft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            Cell(headerRt, "H_Points", 570f, 140f, 34f, "POINTS", 22f, Soft, TextAlignmentOptions.Center, FontStyles.Bold);
            Cell(headerRt, "H_Earned", 720f, 190f, 34f, "COINS EARNED", 22f, Soft, TextAlignmentOptions.Center, FontStyles.Bold);
            Cell(headerRt, "H_Total", 920f, 190f, 34f, "TOTAL COINS", 22f, Soft, TextAlignmentOptions.Center, FontStyles.Bold);

            var rowRoots = new GameObject[10];
            var swatches = new Image[10];
            var names = new TMP_Text[10];
            var roles = new TMP_Text[10];
            var points = new TMP_Text[10];
            var earned = new TMP_Text[10];
            var totals = new TMP_Text[10];

            for (int i = 0; i < 10; i++)
            {
                var rowRt = NewRect("Row_" + (i + 1), card, TopL, TopL, new Vector2(40f, -324f - i * 34f), new Vector2(1120f, 32f));
                AddImage(rowRt, new Color(1f, 1f, 1f, 0.06f));
                rowRoots[i] = rowRt.gameObject;

                swatches[i] = AddImage(NewRect("Swatch", rowRt, MidL, MidL, new Vector2(10f, 0f), new Vector2(24f, 24f)), Color.gray);
                names[i] = Cell(rowRt, "Name", 50f, 330f, 32f, string.Empty, 26f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
                roles[i] = Cell(rowRt, "Role", 390f, 170f, 32f, string.Empty, 24f, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                points[i] = Cell(rowRt, "Points", 570f, 140f, 32f, string.Empty, 26f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
                earned[i] = Cell(rowRt, "Earned", 720f, 190f, 32f, string.Empty, 26f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
                totals[i] = Cell(rowRt, "Total", 920f, 190f, 32f, string.Empty, 26f, Color.white, TextAlignmentOptions.Center, FontStyles.Normal);
            }

            TextMeshProUGUI message = AddText(NewRect("Message", card, TopC, TopC, new Vector2(0f, -676f), new Vector2(1100f, 40f)),
                string.Empty, 28f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);

            Button playAgain = NewButton("PlayAgainButton", card, BotC, BotC, new Vector2(-210f, 30f), new Vector2(380f, 70f),
                "PLAY AGAIN", new Color(0.18f, 0.60f, 0.30f, 1f), 36f);
            Button returnLobby = NewButton("ReturnToLobbyButton", card, BotC, BotC, new Vector2(210f, 30f), new Vector2(380f, 70f),
                "RETURN TO LOBBY", new Color(0.20f, 0.45f, 0.85f, 1f), 36f);

            var ui = holder.AddComponent<ResultsUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("panel").objectReferenceValue = dimRt.gameObject;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("personalText").objectReferenceValue = personal;
            so.FindProperty("reasonText").objectReferenceValue = reason;
            so.FindProperty("summaryText").objectReferenceValue = summary;
            so.FindProperty("messageText").objectReferenceValue = message;
            so.FindProperty("playAgainButton").objectReferenceValue = playAgain;
            so.FindProperty("returnButton").objectReferenceValue = returnLobby;

            var rowsProp = so.FindProperty("rows");
            rowsProp.arraySize = 10;
            for (int i = 0; i < 10; i++)
            {
                var e = rowsProp.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("root").objectReferenceValue = rowRoots[i];
                e.FindPropertyRelative("swatch").objectReferenceValue = swatches[i];
                e.FindPropertyRelative("nameText").objectReferenceValue = names[i];
                e.FindPropertyRelative("roleText").objectReferenceValue = roles[i];
                e.FindPropertyRelative("pointsText").objectReferenceValue = points[i];
                e.FindPropertyRelative("earnedText").objectReferenceValue = earned[i];
                e.FindPropertyRelative("totalText").objectReferenceValue = totals[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            dimRt.gameObject.SetActive(false); // ResultsUI shows it when the round has ended
            return ui;
        }

        // ---------------- Helpers ----------------

        private static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        private static void Remove(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        private static TextMeshProUGUI Cell(RectTransform row, string name, float x, float w, float h, string text, float size, Color color, TextAlignmentOptions align, FontStyles style)
        {
            return AddText(NewRect(name, row, MidL, MidL, new Vector2(x, 0f), new Vector2(w, h)), text, size, color, align, style);
        }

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

        private static TextMeshProUGUI AddFill(string name, RectTransform parent, string text, float size, Color color, TextAlignmentOptions align, FontStyles style, float pad)
        {
            var rt = NewRect(name, parent, Mid, Mid, Vector2.zero, Vector2.zero);
            Stretch(rt, pad, pad * 0.5f, pad, pad * 0.5f);
            var t = AddText(rt, text, size, color, align, style);
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = Mathf.Max(14f, size * 0.5f);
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

            var lr = NewRect("Label", rt, Mid, Mid, Vector2.zero, Vector2.zero);
            Stretch(lr, 0f, 0f, 0f, 0f);
            AddText(lr, label, fontSize, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            return btn;
        }
    }
}
