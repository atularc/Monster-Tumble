using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MonsterTower
{
    // HUD, tips, end card and level menu: uGUI + TextMesh Pro, laid out like the prototype's HTML HUD (540x960 reference).
    public class Ui : MonoBehaviour
    {
        static readonly Color Ink = Art.C("#2b2440"), Teal = Art.C("#22b8a6"), TealEdge = Art.C("#15877a"), Soft = Art.C("#eef0f7"), Sub = Art.C("#5b5470"), Edge = new Color(0.17f, 0.14f, 0.25f, 0.15f);
        Game game; TMP_FontAsset font;
        // Everything below lives in the scene (made once by Monster Tower > 3. Add missing scene objects) and can be edited there.
        // The code never rebuilds it: it only fills in text, shows and hides parts, animates them and wires the buttons.
        [SerializeField] RectTransform canvasRT;
        [SerializeField] TextMeshProUGUI lvText, monText, coachText; [SerializeField] Image coachBg; float coachA, coachWant;
        [SerializeField] RectTransform ballsRow; [SerializeField] List<Image> ballIcons = new List<Image>();
        [SerializeField] CanvasGroup endVeil, lvVeil; [SerializeField] RectTransform endCard, lvCard; [SerializeField] TextMeshProUGUI endTitle, endText; [SerializeField] Image[] endStars = new Image[3];
        [SerializeField] RectTransform winButtons, loseButtons; [SerializeField] TextMeshProUGUI nextLabel;
        float endT = -1; int endStarCount; bool endWin, hasNext;
        [SerializeField] RectTransform grid; float gridT = 9; [SerializeField] TextMeshProUGUI bannerText; float bannerT = -1;
        [SerializeField] Button levelButton, restartButton, undoBtn, replayButton, nextButton, loseUndoButton, retryButton, closeButton;
        [SerializeField] RectTransform monPill; float bumpT = 1; int lastMon = -1, lastBalls = -1; readonly List<float> ballPop = new List<float>();
        [SerializeField] RectTransform bannerRT; [SerializeField] Image bannerBg; [SerializeField] TextMeshProUGUI introText, introSub; [SerializeField] CanvasGroup introCg; float introT = 9;

        public bool Blocking => (endVeil && endVeil.blocksRaycasts) || (lvVeil && lvVeil.blocksRaycasts);
        public bool InScene => canvasRT != null;
        public void AudioUnlock() { }

        public void Build(Game g)
        {
            game = g;
            font = Resources.Load<TMP_FontAsset>("Fonts/Fredoka SDF");
            if (!InScene) { Debug.LogWarning("[MT] The UI is not in the scene yet: run Monster Tower > 3. Add missing scene objects. Using a temporary one."); BuildLayout(); }
            Wire(levelButton, ShowLevels); Wire(restartButton, () => game.Restart()); Wire(undoBtn, () => game.DoUndo());
            Wire(replayButton, () => game.Restart()); Wire(nextButton, () => { if (hasNext) game.Next(); else ShowLevels(); });
            Wire(loseUndoButton, () => game.DoUndo()); Wire(retryButton, () => game.Restart());
            Wire(closeButton, () => SetVeil(lvVeil, false));
            // start hidden (the scene may have them switched on while you edit them)
            SetVeil(endVeil, false); SetVeil(lvVeil, false);
            if (bannerRT) bannerRT.gameObject.SetActive(false);
            if (introCg) introCg.alpha = 0;
        }
        static void Wire(Button b, Action a) { if (b) b.onClick.AddListener(() => a()); }

        // Makes the whole UI under this object. Called once by the editor tool (or as a stand-in if the scene has none).
        public void BuildLayout()
        {
            font = Resources.Load<TMP_FontAsset>("Fonts/Fredoka SDF");
            if (!FindAnyObjectByType<EventSystem>()) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>(); }
            var cgo = new GameObject("UI", typeof(RectTransform)); cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(540, 960); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;
            cgo.AddComponent<GraphicRaycaster>();
            canvasRT = (RectTransform)cgo.transform;

            // ---- top bar: level button, monsters left, restart ----
            var top = Rect("Top", canvasRT, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(532, 48), new Vector2(0.5f, 1));
            var lvBtn = Pill("Level", top, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(118, 46), Color.white, true);
            levelButton = lvBtn.GetComponent<Button>();
            lvText = Label(lvBtn, "Level 1", 19, Ink);
            var mon = monPill = Pill("Monsters", top, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104, 46), Color.white, false);
            var mi = Img("Icon", mon, Art.Get("monsters", "mon_green"), new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(34, 37));
            mi.preserveAspect = true;
            monText = Label(mon, "× 0", 19, Ink); monText.rectTransform.offsetMin = new Vector2(46, 0); monText.alignment = TextAlignmentOptions.MidlineLeft;
            var rs = Pill("Restart", top, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(46, 46), Color.white, true);
            restartButton = rs.GetComponent<Button>();
            Img("Icon", rs, Art.Restart, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));

            // ---- tip bubble ----
            var coach = Rect("Coach", canvasRT, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -72), new Vector2(440, 44), new Vector2(0.5f, 1));
            coachBg = coach.gameObject.AddComponent<Image>(); coachBg.sprite = Art.Round; coachBg.type = Image.Type.Sliced; coachBg.pixelsPerUnitMultiplier = 1.6f; coachBg.color = new Color(Ink.r, Ink.g, Ink.b, 0); coachBg.raycastTarget = false;
            coachText = Label(coach, "", 16, Color.white); coachText.rectTransform.offsetMin = new Vector2(16, 6); coachText.rectTransform.offsetMax = new Vector2(-16, -6);

            // ---- bottom bar: balls left, undo ----
            var bot = Rect("Bottom", canvasRT, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(532, 48), new Vector2(0.5f, 0));
            ballsRow = Pill("Balls", bot, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(60, 46), new Color(1, 1, 1, 0.85f), false);
            ballIcons.Clear();
            for (int i = 0; i < 6; i++) { var b = Img("Ball" + (i + 1), ballsRow, Art.Get("fx", "ball"), new Vector2(0, 0.5f), new Vector2(24 + i * 30, 0), new Vector2(24, 24)); b.preserveAspect = true; ballIcons.Add(b); }
            undoBtn = Pill("Undo", bot, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(86, 46), Color.white, true).GetComponent<Button>();
            Label((RectTransform)undoBtn.transform, "Undo", 19, Ink);

            // ---- combo banner: white text on a solid colour pill, readable on any background, no outlines ----
            var br = bannerRT = Rect("Banner", canvasRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(330, 64), new Vector2(0.5f, 0.5f));
            bannerBg = br.gameObject.AddComponent<Image>(); bannerBg.sprite = Art.Round; bannerBg.type = Image.Type.Sliced; bannerBg.pixelsPerUnitMultiplier = 1f; bannerBg.raycastTarget = false; bannerBg.color = Teal;
            bannerText = Label(br, "Double topple!", 32, Color.white); br.gameObject.SetActive(false);

            // ---- level intro: big number that drops in, world name under it ----
            var ir = Rect("Intro", canvasRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(400, 110), new Vector2(0.5f, 0.5f));
            introCg = ir.gameObject.AddComponent<CanvasGroup>(); introCg.blocksRaycasts = false; introCg.alpha = 0;
            introText = Label(Rect("Title", ir, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 70), new Vector2(0.5f, 1)), "Level 1", 56, Ink);
            introSub = Label(Rect("World", ir, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 34), new Vector2(0.5f, 0)), "Candy", 20, Sub);

            BuildEnd(); BuildLevels();
        }

        // ---------------- end card ----------------
        void BuildEnd()
        {
            endVeil = Veil("EndCard", out endCard, new Vector2(340, 300));
            var stars = Rect("Stars", endCard, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(220, 74), new Vector2(0.5f, 1));
            for (int i = 0; i < 3; i++) { endStars[i] = Img("Star" + (i + 1), stars, Art.Get("fx", "star"), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 68, i == 1 ? 10 : -2), new Vector2(62, 62)); endStars[i].preserveAspect = true; }
            endTitle = Label(Rect("Title", endCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -100), new Vector2(-30, 40), new Vector2(0.5f, 1)), "Perfect topple!", 31, Ink);
            endText = Label(Rect("Text", endCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -146), new Vector2(-36, 52), new Vector2(0.5f, 1)), "1 ball used. Best: 1.", 17, Sub);
            endText.textWrappingMode = TextWrappingModes.Normal;
            winButtons = Rect("WinButtons", endCard, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(300, 52), new Vector2(0.5f, 0));
            replayButton = Button(winButtons, "Replay", new Vector2(-72, 0), 118, Soft, Ink, false, out _);
            nextButton = Button(winButtons, "Next", new Vector2(70, 0), 140, Teal, Color.white, true, out nextLabel);
            loseButtons = Rect("LoseButtons", endCard, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(300, 52), new Vector2(0.5f, 0));
            loseUndoButton = Button(loseButtons, "Undo", new Vector2(-72, 0), 118, Soft, Ink, false, out _);
            retryButton = Button(loseButtons, "Retry", new Vector2(70, 0), 140, Teal, Color.white, true, out _);
            loseButtons.gameObject.SetActive(false);
        }

        public void ShowEnd(bool win, string title, string text, int stars, bool hasNext)
        {
            endWin = win; endStarCount = stars; this.hasNext = hasNext;
            winButtons.gameObject.SetActive(win); loseButtons.gameObject.SetActive(!win);
            if (nextLabel) nextLabel.text = hasNext ? "Next" : "Levels";
            endCard.sizeDelta = new Vector2(endCard.sizeDelta.x, win ? 300 : 230);
            endStars[0].transform.parent.gameObject.SetActive(win);
            ((RectTransform)endTitle.transform.parent).anchoredPosition = new Vector2(0, win ? -100 : -30);
            ((RectTransform)endText.transform.parent).anchoredPosition = new Vector2(0, win ? -146 : -76);
            endTitle.text = title; endText.text = text;
            for (int i = 0; i < 3; i++) { endStars[i].color = i < stars ? Color.white : new Color(0.85f, 0.85f, 0.9f, 0.5f); endStars[i].transform.localScale = Vector3.zero; }
            endT = win ? -0.15f : -0.1f;   // the card appears after a short beat
            endVeil.alpha = 0;
        }
        public void HideEnd() { endT = -1; SetVeil(endVeil, false); endVeil.alpha = 0; }

        // ---------------- level menu ----------------
        void BuildLevels()
        {
            lvVeil = Veil("LevelMenu", out lvCard, new Vector2(380, 560));
            Label(Rect("Title", lvCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -20), new Vector2(0, 40), new Vector2(0.5f, 1)), "Levels", 31, Ink);
            grid = Rect("Grid", lvCard, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -74), new Vector2(340, 400), new Vector2(0.5f, 1));
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(60, 60); gl.spacing = new Vector2(10, 10); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 5; gl.childAlignment = TextAnchor.UpperCenter;
            for (int i = 0; i < Levels.All.Length; i++) MakeCell(i);
            var close = Rect("Close", lvCard, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(120, 48), new Vector2(0.5f, 0));
            closeButton = Button(close, "Close", Vector2.zero, 120, Soft, Ink, false, out _);
        }

        // one level button: background, number, three stars
        Transform MakeCell(int i)
        {
            var b = new GameObject("L" + (i + 1), typeof(RectTransform)); b.transform.SetParent(grid, false);
            var im = b.AddComponent<Image>(); im.sprite = Art.Round; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2.4f; im.color = Soft;
            var bt = b.AddComponent<Button>(); bt.targetGraphic = im; b.AddComponent<Squish>();
            var cb = bt.colors; cb.disabledColor = new Color(1, 1, 1, 0.55f); bt.colors = cb;
            Label((RectTransform)b.transform, (i + 1).ToString(), 21, Ink);
            for (int s = 0; s < 3; s++) Img("Star" + (s + 1), (RectTransform)b.transform, Art.Get("fx", "star"), new Vector2(0.5f, 0), new Vector2((s - 1) * 15, 13), new Vector2(14, 14)).gameObject.SetActive(false);
            return b.transform;
        }

        void ShowLevels()
        {
            var all = Levels.All;
            while (grid.childCount < all.Length) MakeCell(grid.childCount);
            for (int i = 0; i < grid.childCount; i++)
            {
                var cell = grid.GetChild(i); cell.gameObject.SetActive(i < all.Length); if (i >= all.Length) continue;
                int idx = i; bool open = Game.Unlocked(i), cur = i == game.LevelIndex; int st = Game.StarsOf(i);
                var im = cell.GetComponent<Image>(); var bt = cell.GetComponent<Button>();
                Color world = all[i].world == "meadow" ? Art.C("#e3f6dc") : all[i].world == "sunset" ? Art.C("#ffe6d2") : Art.C("#ffe1ef");
                im.color = cur ? Teal : open ? world : Soft;
                bt.interactable = open;
                bt.onClick.RemoveAllListeners(); bt.onClick.AddListener(() => { SetVeil(lvVeil, false); game.LoadLevel(idx); });
                var n = cell.GetComponentInChildren<TextMeshProUGUI>(true);
                if (n) { n.text = (i + 1).ToString(); n.color = cur ? Color.white : Ink; n.rectTransform.offsetMin = new Vector2(0, st > 0 ? 14 : 0); }
                for (int s = 0; s < 3; s++)
                {
                    var si = cell.Find("Star" + (s + 1)); if (!si) continue;
                    si.gameObject.SetActive(st > 0);
                    si.GetComponent<Image>().color = s < st ? Color.white : new Color(1, 1, 1, 0.3f);
                }
            }
            SetVeil(lvVeil, true); lvVeil.alpha = 0; lvCard.localScale = Vector3.one * 0.85f; gridT = 0;
        }

        // ---------------- HUD ----------------
        public void Refresh(int lv, int monsters, int balls, int maxBalls)
        {
            if (!lvText) return;
            lvText.text = "Level " + (lv + 1);
            monText.text = "× " + monsters;
            while (ballIcons.Count < maxBalls) { var b = Img("Ball", ballsRow, Art.Get("fx", "ball"), new Vector2(0, 0.5f), Vector2.zero, new Vector2(24, 24)); b.preserveAspect = true; ballIcons.Add(b); }
            for (int i = 0; i < ballIcons.Count; i++)
            {
                var b = ballIcons[i]; b.gameObject.SetActive(i < maxBalls);
                ((RectTransform)b.transform).anchoredPosition = new Vector2(24 + i * 30, 0);
                bool used = i >= balls;
                b.color = new Color(1, 1, 1, used ? 0.22f : 1);
                while (ballPop.Count <= i) ballPop.Add(1);
                if (lastBalls >= 0 && used && i < lastBalls) ballPop[i] = 0;          // just fired: shrink away with a pop
                if (lastBalls >= 0 && !used && i >= lastBalls) ballPop[i] = -1;       // given back by undo: grow back
                if (lastBalls < 0) ballPop[i] = 1;
                b.transform.localScale = Vector3.one * (used ? 0.7f : 1);
            }
            ballsRow.sizeDelta = new Vector2(24 + maxBalls * 30 - 6, 46);
            if (lastMon >= 0 && monsters != lastMon) bumpT = 0;
            lastMon = monsters; lastBalls = balls;
            if (undoBtn) undoBtn.interactable = true;
        }

        public void Coach(string text)
        {
            if (string.IsNullOrEmpty(text)) { coachWant = 0; return; }
            coachText.text = text; coachWant = 1;
            float w = Mathf.Min(470, coachText.GetPreferredValues(text, 2000, 40).x + 44);
            coachText.textWrappingMode = TextWrappingModes.Normal;
            var rt = (RectTransform)coachBg.transform;
            float h = coachText.GetPreferredValues(text, w - 32, 400).y + 16;
            rt.sizeDelta = new Vector2(w, Mathf.Max(40, h));
        }

        public void Banner(string text, Color c)
        {
            bannerText.text = text; bannerText.color = Color.white; bannerBg.color = c; bannerT = 0;
            bannerRT.sizeDelta = new Vector2(bannerText.GetPreferredValues(text, 2000, 60).x + 56, 64);
            bannerRT.gameObject.SetActive(true);
        }
        public void Bump() { bumpT = 0; }
        public void Intro(int n, string world)
        {
            introText.text = "Level " + n; introSub.text = world == "meadow" ? "Meadow" : world == "sunset" ? "Sunset" : "Candy";
            introT = 0;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            coachA = Mathf.MoveTowards(coachA, coachWant, dt / 0.35f);
            if (coachBg) { coachBg.color = new Color(Ink.r, Ink.g, Ink.b, 0.9f * coachA); coachText.alpha = coachA; }

            if (endT > -1 && endT < 5)
            {
                float prev = endT; endT += dt;
                if (prev < 0 && endT >= 0) SetVeil(endVeil, true);
                if (endT >= 0)
                {
                    endVeil.alpha = Mathf.Clamp01(endT / 0.25f);
                    endCard.localScale = Vector3.one * Back(Mathf.Clamp01(endT / 0.35f), 0.85f);
                    for (int i = 0; i < 3 && endWin; i++) endStars[i].transform.localScale = Vector3.one * Back(Mathf.Clamp01((endT - 0.25f - i * 0.18f) / 0.4f), 0, 2.2f);
                }
            }
            if (lvVeil && lvVeil.blocksRaycasts && gridT < 2)
            {
                gridT += dt;
                for (int i = 0; i < grid.childCount; i++) grid.GetChild(i).localScale = Vector3.one * Back(Mathf.Clamp01((gridT - 0.08f - i * 0.025f) / 0.3f), 0, 1.8f);
            }
            if (lvVeil && lvVeil.blocksRaycasts && lvVeil.alpha < 1) { lvVeil.alpha = Mathf.Min(1, lvVeil.alpha + dt / 0.25f); lvCard.localScale = Vector3.one * Back(lvVeil.alpha, 0.85f); }

            // HUD life: the monster counter bumps when one falls, used balls pop away
            bumpT += dt;
            if (monPill) monPill.localScale = Vector3.one * (bumpT < 0.45f ? 1 + Mathf.Sin(bumpT / 0.45f * Mathf.PI) * 0.18f * (1 - bumpT / 0.45f) + Mathf.Sin(bumpT / 0.45f * Mathf.PI) * 0.06f : 1);
            for (int i = 0; i < ballIcons.Count && i < ballPop.Count; i++)
            {
                if (ballPop[i] >= 1) continue;
                bool used = ballIcons[i].color.a < 0.5f;
                if (ballPop[i] < 0) ballPop[i] = 0;
                ballPop[i] = Mathf.Min(1, ballPop[i] + dt / 0.35f); float k = ballPop[i];
                ballIcons[i].transform.localScale = Vector3.one * (used ? Mathf.Lerp(1.35f, 0.7f, k * k) : Back(k, 0.3f, 2.2f));
            }
            if (introT < 2.2f)
            {
                introT += dt; float k = introT;
                introCg.alpha = k < 0.25f ? k / 0.25f : k > 1.7f ? Mathf.Clamp01((2.2f - k) / 0.5f) : 1;
                ((RectTransform)introCg.transform).anchoredPosition = new Vector2(0, 150 + (1 - Back(Mathf.Clamp01(k / 0.45f), 0, 1.4f)) * 60);
                introCg.transform.localScale = Vector3.one * Back(Mathf.Clamp01(k / 0.45f), 0.7f, 1.8f);
            }
            if (bannerT >= 0)
            {
                bannerT += dt; float k = bannerT / 1.4f;
                var tr = bannerText.transform.parent;
                tr.localScale = Vector3.one * (k < 0.2f ? Back(k / 0.2f, 0.3f, 2.6f) : 1);
                tr.localRotation = Quaternion.Euler(0, 0, k < 0.2f ? (1 - k / 0.2f) * -8 : 0);
                float fade = k > 0.75f ? Mathf.Clamp01((1 - k) / 0.25f) : 1; bannerText.alpha = fade; var bc = bannerBg.color; bc.a = fade; bannerBg.color = bc;
                ((RectTransform)tr).anchoredPosition = new Vector2(0, 220 + k * 30);
                if (k >= 1) { bannerT = -1; tr.gameObject.SetActive(false); }
            }
        }

        // overshoot ease from a to 1
        static float Back(float x, float from, float s = 1.6f) { x = Mathf.Clamp01(x); float c = s + 1, e = 1 + c * Mathf.Pow(x - 1, 3) + s * Mathf.Pow(x - 1, 2); return Mathf.LerpUnclamped(from, 1, e); }

        // ---------------- builders ----------------
        static RectTransform Rect(string name, RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.sizeDelta = size; rt.anchoredPosition = pos; return rt;
        }
        RectTransform Pill(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c, bool button)
        {
            var piv = new Vector2(anchor.x, 0.5f);
            // a soft darker edge under each pill, like the prototype's 0 3px 0 shadow
            var edge = Rect(name + "Edge", parent, anchor, anchor, pos + new Vector2(0, -3), size, piv);
            var ei = edge.gameObject.AddComponent<Image>(); ei.sprite = Art.Round; ei.type = Image.Type.Sliced; ei.pixelsPerUnitMultiplier = 64f / Mathf.Min(size.x, size.y) * 0.95f; ei.color = Edge; ei.raycastTarget = false;
            var rt = Rect(name, parent, anchor, anchor, pos, size, piv);
            var im = rt.gameObject.AddComponent<Image>(); im.sprite = Art.Round; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 64f / Mathf.Min(size.x, size.y) * 0.95f; im.color = c;
            if (button) { var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = im; Press(b, rt, edge); rt.gameObject.AddComponent<Squish>().edge = edge; }
            else im.raycastTarget = false;
            return rt;
        }
        Button Button(RectTransform parent, string text, Vector2 pos, float w, Color bg, Color fg, bool big, out TextMeshProUGUI label)
        {
            var edgeCol = big ? TealEdge : Edge;
            var rt = Pill(text, parent, new Vector2(0.5f, 0.5f), pos, new Vector2(w, big ? 52 : 48), bg, true);
            var edge = parent.Find(text + "Edge"); if (edge) { edge.GetComponent<Image>().color = edgeCol; ((RectTransform)edge).anchoredPosition = pos + new Vector2(0, big ? -4 : -3); }
            label = Label(rt, text, big ? 21 : 18, fg);
            return rt.GetComponent<Button>();
        }
        static void Press(Button b, RectTransform rt, RectTransform edge)
        {
            var cb = b.colors; cb.pressedColor = new Color(0.94f, 0.94f, 0.94f); cb.highlightedColor = Color.white; cb.selectedColor = Color.white; b.colors = cb;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
        }
        Image Img(string name, RectTransform parent, Sprite s, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = Rect(name, parent, anchor, anchor, pos, size, new Vector2(0.5f, 0.5f));
            var im = rt.gameObject.AddComponent<Image>(); im.sprite = s; im.raycastTarget = false; return im;
        }
        TextMeshProUGUI Label(RectTransform parent, string text, float size, Color c)
        {
            var go = new GameObject("Text", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<TextMeshProUGUI>(); if (font) t.font = font;
            t.text = text; t.fontSize = size; t.color = c; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.fontStyle = FontStyles.Normal;
            return t;
        }
        CanvasGroup Veil(string name, out RectTransform card, Vector2 cardSize)
        {
            var v = Rect(name, canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            var vi = v.gameObject.AddComponent<Image>(); vi.color = new Color(Ink.r, Ink.g, Ink.b, 0.55f);
            var cg = v.gameObject.AddComponent<CanvasGroup>(); SetVeil(cg, false); cg.alpha = 0;
            card = Rect("Card", v, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, cardSize, new Vector2(0.5f, 0.5f));
            var ci = card.gameObject.AddComponent<Image>(); ci.sprite = Art.Round; ci.type = Image.Type.Sliced; ci.pixelsPerUnitMultiplier = 1.1f; ci.color = Color.white;
            return cg;
        }
        static void SetVeil(CanvasGroup cg, bool on) { if (!cg) return; cg.blocksRaycasts = on; cg.interactable = on; if (!on) cg.alpha = 0; cg.gameObject.SetActive(on); }
    }
}

