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
        RectTransform canvasRT;
        TextMeshProUGUI lvText, monText, coachText; Image coachBg; float coachA, coachWant;
        RectTransform ballsRow; readonly List<Image> ballIcons = new List<Image>();
        CanvasGroup endVeil, lvVeil; RectTransform endCard, lvCard; TextMeshProUGUI endTitle, endText; readonly Image[] endStars = new Image[3];
        RectTransform endBtns; float endT = -1; int endStarCount; bool endWin;
        RectTransform grid; float gridT = 9; TextMeshProUGUI bannerText; float bannerT = -1;
        Button undoBtn; RectTransform monPill; float bumpT = 1; int lastMon = -1, lastBalls = -1; readonly List<float> ballPop = new List<float>();
        RectTransform bannerRT; Image bannerBg; TextMeshProUGUI introText, introSub; CanvasGroup introCg; float introT = 9;

        public bool Blocking => (endVeil && endVeil.blocksRaycasts) || (lvVeil && lvVeil.blocksRaycasts);
        public void AudioUnlock() { }

        public void Build(Game g)
        {
            game = g;
            font = Resources.Load<TMP_FontAsset>("Fonts/Fredoka SDF");
            if (!FindAnyObjectByType<EventSystem>()) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>(); }
            var cgo = new GameObject("UI", typeof(RectTransform)); cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(540, 960); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;
            cgo.AddComponent<GraphicRaycaster>();
            canvasRT = (RectTransform)cgo.transform;

            // ---- top bar: level button, monsters left, restart ----
            var top = Rect("Top", canvasRT, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(532, 48), new Vector2(0.5f, 1));
            var lvBtn = Pill("Level", top, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(118, 46), Color.white, () => ShowLevels());
            lvText = Label(lvBtn, "Level 1", 19, Ink);
            var mon = monPill = Pill("Monsters", top, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104, 46), Color.white, null);
            var mi = Img("Icon", mon, Art.Get("monsters", "mon_green"), new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(34, 37));
            mi.preserveAspect = true;
            monText = Label(mon, "× 0", 19, Ink); monText.rectTransform.offsetMin = new Vector2(46, 0); monText.alignment = TextAlignmentOptions.MidlineLeft;
            var rs = Pill("Restart", top, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(46, 46), Color.white, () => game.Restart());
            Img("Icon", rs, Art.Restart, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));

            // ---- tip bubble ----
            var coach = Rect("Coach", canvasRT, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -72), new Vector2(440, 44), new Vector2(0.5f, 1));
            coachBg = coach.gameObject.AddComponent<Image>(); coachBg.sprite = Art.Round; coachBg.type = Image.Type.Sliced; coachBg.pixelsPerUnitMultiplier = 1.6f; coachBg.color = new Color(Ink.r, Ink.g, Ink.b, 0.9f); coachBg.raycastTarget = false;
            coachText = Label(coach, "", 16, Color.white); coachText.rectTransform.offsetMin = new Vector2(16, 6); coachText.rectTransform.offsetMax = new Vector2(-16, -6);
            var fit = coach.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            // ---- bottom bar: balls left, undo ----
            var bot = Rect("Bottom", canvasRT, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(532, 48), new Vector2(0.5f, 0));
            var bp = Pill("Balls", bot, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(60, 46), new Color(1, 1, 1, 0.85f), null);
            ballsRow = bp;
            undoBtn = Pill("Undo", bot, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(86, 46), Color.white, () => game.DoUndo()).GetComponent<Button>();
            Label((RectTransform)undoBtn.transform, "Undo", 19, Ink);

            // ---- combo banner ----
            // combo banner: white text on a solid colour pill, readable on any background, no outlines
            var br = bannerRT = Rect("Banner", canvasRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(330, 64), new Vector2(0.5f, 0.5f));
            bannerBg = br.gameObject.AddComponent<Image>(); bannerBg.sprite = Art.Round; bannerBg.type = Image.Type.Sliced; bannerBg.pixelsPerUnitMultiplier = 1f; bannerBg.raycastTarget = false;
            bannerText = Label(br, "", 32, Color.white); br.gameObject.SetActive(false);

            // level intro: big number that drops in, world name under it
            var ir = Rect("Intro", canvasRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(400, 110), new Vector2(0.5f, 0.5f));
            introCg = ir.gameObject.AddComponent<CanvasGroup>(); introCg.blocksRaycasts = false; introCg.alpha = 0;
            introText = Label(Rect("T", ir, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 70), new Vector2(0.5f, 1)), "", 56, Ink);
            introSub = Label(Rect("S", ir, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 34), new Vector2(0.5f, 0)), "", 20, Sub);

            BuildEnd(); BuildLevels();
        }

        // ---------------- end card ----------------
        void BuildEnd()
        {
            endVeil = Veil("EndVeil", out endCard, new Vector2(340, 300));
            var stars = Rect("Stars", endCard, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(220, 74), new Vector2(0.5f, 1));
            for (int i = 0; i < 3; i++) { endStars[i] = Img("Star" + i, stars, Art.Get("fx", "star"), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 68, i == 1 ? 10 : -2), new Vector2(62, 62)); endStars[i].preserveAspect = true; }
            endTitle = Label(Rect("Title", endCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -98), new Vector2(-30, 40), new Vector2(0.5f, 1)), "Toppled!", 31, Ink);
            endText = Label(Rect("Text", endCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -142), new Vector2(-36, 52), new Vector2(0.5f, 1)), "", 17, Sub);
            endText.textWrappingMode = TextWrappingModes.Normal;
            endBtns = Rect("Buttons", endCard, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(300, 52), new Vector2(0.5f, 0));
        }

        public void ShowEnd(bool win, string title, string text, int stars, bool hasNext)
        {
            endWin = win; endStarCount = stars;
            foreach (Transform c in endBtns) Destroy(c.gameObject);
            endCard.sizeDelta = new Vector2(340, win ? 300 : 230);
            endCard.Find("Stars").gameObject.SetActive(win);
            ((RectTransform)endTitle.transform.parent).anchoredPosition = new Vector2(0, win ? -100 : -30);
            ((RectTransform)endText.transform.parent).anchoredPosition = new Vector2(0, win ? -146 : -76);
            endTitle.text = title; endText.text = text;
            if (win)
            {
                Button(endBtns, "Replay", new Vector2(-72, 0), 118, Soft, Ink, () => game.Restart());
                Button(endBtns, hasNext ? "Next" : "Levels", new Vector2(70, 0), 140, Teal, Color.white, () => { if (hasNext) game.Next(); else ShowLevels(); }, true);
            }
            else
            {
                Button(endBtns, "Undo", new Vector2(-72, 0), 118, Soft, Ink, () => game.DoUndo());
                Button(endBtns, "Retry", new Vector2(70, 0), 140, Teal, Color.white, () => game.Restart(), true);
            }
            for (int i = 0; i < 3; i++) { endStars[i].color = i < stars ? Color.white : new Color(0.85f, 0.85f, 0.9f, 0.5f); endStars[i].transform.localScale = Vector3.zero; }
            endT = win ? -0.15f : -0.1f;   // the card appears after a short beat
            endVeil.alpha = 0;
        }
        public void HideEnd() { endT = -1; SetVeil(endVeil, false); endVeil.alpha = 0; }

        // ---------------- level menu ----------------
        void BuildLevels()
        {
            lvVeil = Veil("LevelVeil", out lvCard, new Vector2(380, 560));
            Label(Rect("Title", lvCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -20), new Vector2(0, 40), new Vector2(0.5f, 1)), "Levels", 31, Ink);
            grid = Rect("Grid", lvCard, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -74), new Vector2(340, 400), new Vector2(0.5f, 1));
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(60, 60); gl.spacing = new Vector2(10, 10); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 5; gl.childAlignment = TextAnchor.UpperCenter;
            var close = Rect("Close", lvCard, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(120, 48), new Vector2(0.5f, 0));
            Button(close, "Close", Vector2.zero, 120, Soft, Ink, () => { SetVeil(lvVeil, false); });
        }

        void ShowLevels()
        {
            foreach (Transform c in grid) Destroy(c.gameObject);
            var all = Levels.All;
            for (int i = 0; i < all.Length; i++)
            {
                int idx = i; bool open = Game.Unlocked(i), cur = i == game.LevelIndex; int st = Game.StarsOf(i);
                var b = new GameObject("L" + (i + 1), typeof(RectTransform)); b.transform.SetParent(grid, false);
                var im = b.AddComponent<Image>(); im.sprite = Art.Round; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2.4f;
                Color world = all[i].world == "meadow" ? Art.C("#e3f6dc") : all[i].world == "sunset" ? Art.C("#ffe6d2") : Art.C("#ffe1ef");
                im.color = cur ? Teal : open ? world : Soft;
                var bt = b.AddComponent<Button>(); bt.targetGraphic = im; bt.interactable = open; b.AddComponent<Squish>();
                var cb = bt.colors; cb.disabledColor = new Color(1, 1, 1, 0.55f); bt.colors = cb;
                bt.onClick.AddListener(() => { SetVeil(lvVeil, false); game.LoadLevel(idx); });
                var n = Label((RectTransform)b.transform, (i + 1).ToString(), 21, cur ? Color.white : Ink);
                n.rectTransform.offsetMin = new Vector2(0, st > 0 ? 14 : 0);
                for (int s = 0; s < 3 && st > 0; s++)
                {
                    var si = Img("s", (RectTransform)b.transform, Art.Get("fx", "star"), new Vector2(0.5f, 0), new Vector2((s - 1) * 15, 13), new Vector2(14, 14));
                    si.color = s < st ? Color.white : new Color(1, 1, 1, 0.3f);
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
        RectTransform Pill(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c, Action onClick)
        {
            var piv = new Vector2(anchor.x, 0.5f);
            // a soft darker edge under each pill, like the prototype's 0 3px 0 shadow
            var edge = Rect(name + "Edge", parent, anchor, anchor, pos + new Vector2(0, -3), size, piv);
            var ei = edge.gameObject.AddComponent<Image>(); ei.sprite = Art.Round; ei.type = Image.Type.Sliced; ei.pixelsPerUnitMultiplier = 64f / Mathf.Min(size.x, size.y) * 0.95f; ei.color = Edge; ei.raycastTarget = false;
            var rt = Rect(name, parent, anchor, anchor, pos, size, piv);
            var im = rt.gameObject.AddComponent<Image>(); im.sprite = Art.Round; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 64f / Mathf.Min(size.x, size.y) * 0.95f; im.color = c;
            if (onClick != null) { var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.onClick.AddListener(() => onClick()); Press(b, rt, edge); rt.gameObject.AddComponent<Squish>().edge = edge; }
            else im.raycastTarget = false;
            return rt;
        }
        void Button(RectTransform parent, string text, Vector2 pos, float w, Color bg, Color fg, Action onClick, bool big = false)
        {
            var edgeCol = big ? TealEdge : Edge;
            var rt = Pill(text, parent, new Vector2(0.5f, 0.5f), pos, new Vector2(w, big ? 52 : 48), bg, onClick);
            var edge = parent.Find(text + "Edge"); if (edge) { edge.GetComponent<Image>().color = edgeCol; ((RectTransform)edge).anchoredPosition = pos + new Vector2(0, big ? -4 : -3); }
            Label(rt, text, big ? 21 : 18, fg);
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
        static void SetVeil(CanvasGroup cg, bool on) { cg.blocksRaycasts = on; cg.interactable = on; if (!on) cg.alpha = 0; cg.gameObject.SetActive(on); }
    }
}

namespace MonsterTower
{
    // Press feedback for every button: squash down on touch, spring back past 1 on release.
    public class Squish : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform edge; bool down; float s = 1, v;
        public void OnPointerDown(PointerEventData e) { down = true; }
        public void OnPointerUp(PointerEventData e) { if (down) v += 4; down = false; }
        public void OnPointerExit(PointerEventData e) { down = false; }
        void Update()
        {
            float target = down ? 0.9f : 1f, dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            v += (target - s) * 400 * dt; v *= Mathf.Exp(-18 * dt); s += v * dt;
            if (Mathf.Abs(s - 1) < 0.0005f && Mathf.Abs(v) < 0.001f && !down) { s = 1; v = 0; }
            transform.localScale = new Vector3(s, s, 1);
            if (edge) edge.localScale = transform.localScale;
        }
    }
}
