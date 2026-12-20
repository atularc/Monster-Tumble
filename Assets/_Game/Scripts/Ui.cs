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
        static readonly Color Ink = Art.C("#2b2440"), Teal = Art.C("#22b8a6"), TealEdge = Art.C("#15877a"), Soft = Art.C("#eef0f7"), Coral = Art.C("#ff7a6b"), CoralEdge = Art.C("#d65446"), Sub = Art.C("#5b5470"), Edge = new Color(0.17f, 0.14f, 0.25f, 0.15f);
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
        [SerializeField] TextMeshProUGUI ballText; float ballBumpT = 1;
        [SerializeField] RectTransform monPill; float bumpT = 1; int lastMon = -1, lastBalls = -1; readonly List<float> ballPop = new List<float>();
        [SerializeField] RectTransform bannerRT; [SerializeField] Image bannerBg; [SerializeField] TextMeshProUGUI introText, introSub; [SerializeField] CanvasGroup introCg; float introT = 9;

        [Header("Level start banner")]
        [SerializeField] CanvasGroup lvStartCg; [SerializeField] Image lvStartScrim, lvStartPillBg; [SerializeField] RectTransform lvStartCard, lvStartPill;
        [SerializeField] TextMeshProUGUI lvStartNum, lvStartWorld; float lvStartT = 9;
        const float LvStartLen = 1.05f;
        public bool IntroPlaying => lvStartT < LvStartLen;

        [Header("Aim cancel strip")]
        [SerializeField] RectTransform cancelRT; [SerializeField] Image cancelBg; [SerializeField] TextMeshProUGUI cancelText; float cancelA, cancelHot; bool cancelOn, cancelIn;

        [Header("Loading and finale")]
        [SerializeField] CanvasGroup loadCg; [SerializeField] RectTransform loadFill; [SerializeField] TextMeshProUGUI loadPct, loadTip;
        [SerializeField] CanvasGroup finCg; [SerializeField] RectTransform finCard; [SerializeField] TextMeshProUGUI finText; [SerializeField] Button finButton; [SerializeField] Image[] finStars = new Image[3];
        [SerializeField] RectTransform logoRT; [SerializeField] List<RectTransform> logoBack = new List<RectTransform>(), logoFront = new List<RectTransform>(); [SerializeField] List<Vector2> logoPos = new List<Vector2>(); [SerializeField] List<int> logoWord = new List<int>();
        float loadT = -1, loadDur = 1; Action loadDone; float finT = -1;
        static readonly string[] Tips = {
            "Hit the TNT to blow the whole tower!", "Ice takes 2 hits, stone takes 3.", "Steel never breaks: aim around it.",
            "Knock out the bottom and let gravity do the rest.", "Monsters only count once they fall off the cliff.",
            "Every ball counts: plan your shots.", "Balls bounce off monsters. Hit the blocks!", "Undo a bad shot and try another plan." };

        [Header("Tutorial")]
        [SerializeField] RectTransform tutHand, tutRing, blockCard; [SerializeField] Image cardIcon; [SerializeField] TextMeshProUGUI cardTitle, cardText;
        bool handOn; Vector2 handTarget; float handT, cardT = 9;

        public bool Blocking => (endVeil && endVeil.blocksRaycasts) || (lvVeil && lvVeil.blocksRaycasts) || (loadCg && loadCg.blocksRaycasts) || (finCg && finCg.blocksRaycasts);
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
            SetVeil(endVeil, false); SetVeil(lvVeil, false); SetVeil(finCg, false);
            Wire(finButton, () => { SetVeil(finCg, false); finT = -1; Loading(1.1f, () => game.LoadLevel(0)); });
            if (bannerRT) bannerRT.gameObject.SetActive(false);
            if (introCg) introCg.alpha = 0;
            if (tutHand) tutHand.gameObject.SetActive(false);
            if (tutRing) tutRing.gameObject.SetActive(false);
            if (blockCard) blockCard.gameObject.SetActive(false);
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
            for (int i = 0; i < 6; i++) { var b = Img("Ball" + (i + 1), ballsRow, BallSprite, new Vector2(0, 0.5f), new Vector2(24 + i * 30, 0), new Vector2(24, 24)); b.preserveAspect = true; ballIcons.Add(b); }
            undoBtn = Pill("Undo", bot, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(86, 46), Color.white, true).GetComponent<Button>();
            Label((RectTransform)undoBtn.transform, "Undo", 19, Ink);

            StyleHud();

            // ---- combo banner: white text on a solid colour pill, readable on any background, no outlines ----
            var br = bannerRT = Rect("Banner", canvasRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(330, 64), new Vector2(0.5f, 0.5f));
            bannerBg = br.gameObject.AddComponent<Image>(); bannerBg.sprite = Art.Round; bannerBg.type = Image.Type.Sliced; bannerBg.pixelsPerUnitMultiplier = 1f; bannerBg.raycastTarget = false; bannerBg.color = Teal;
            bannerText = Label(br, "Double topple!", 32, Color.white); br.gameObject.SetActive(false);

            // ---- level intro: big number that drops in, world name under it ----
            var ir = Rect("Intro", canvasRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(400, 110), new Vector2(0.5f, 0.5f));
            introCg = ir.gameObject.AddComponent<CanvasGroup>(); introCg.blocksRaycasts = false; introCg.alpha = 0;
            introText = Label(Rect("Title", ir, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 70), new Vector2(0.5f, 1)), "Level 1", 56, Ink);
            introSub = Label(Rect("World", ir, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 34), new Vector2(0.5f, 0)), "Candy", 20, Sub);

            BuildEnd(); BuildLevels(); AddMissingParts();
        }

        // Adds UI parts that newer versions of the game need, without touching anything already in the scene.
        public void AddMissingParts()
        {
            if (!canvasRT) return;
            font = Resources.Load<TMP_FontAsset>("Fonts/Fredoka SDF");
            if (!tutRing)
            {
                tutRing = Rect("TutorialTarget", canvasRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92, 92), new Vector2(0.5f, 0.5f));
                var ri = tutRing.gameObject.AddComponent<Image>(); ri.sprite = Art.Ring; ri.color = Teal; ri.raycastTarget = false;
                tutRing.gameObject.SetActive(false);
            }
            if (!tutHand)
            {
                tutHand = Rect("TutorialPointer", canvasRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50, 50), new Vector2(0.5f, 0.5f));
                var hi = tutHand.gameObject.AddComponent<Image>(); hi.sprite = Art.Ring; hi.color = new Color(Ink.r, Ink.g, Ink.b, 0.45f); hi.raycastTarget = false;
                var dot = Img("Touch", tutHand, Art.Circle, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42, 42)); dot.color = new Color(1, 1, 1, 0.95f);
                tutHand.gameObject.SetActive(false);
            }
            if (!loadCg) BuildLoading();
            if (loadCg && !logoRT) BuildLogo();
            if (!finCg) BuildFinale();
            if (!lvStartCg) BuildLevelStart();
            if (!cancelRT) BuildCancelStrip();
            if (!blockCard)
            {
                blockCard = Rect("NewBlockCard", canvasRT, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -128), new Vector2(330, 96), new Vector2(0.5f, 1));
                var bi = blockCard.gameObject.AddComponent<Image>(); bi.sprite = Art.Round; bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = 1.4f; bi.color = Color.white; bi.raycastTarget = false;
                cardIcon = Img("Icon", blockCard, Art.Get("blocks", "ice"), new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(54, 54)); cardIcon.preserveAspect = true;
                var tag = Rect("Badge", blockCard, new Vector2(0, 1), new Vector2(0, 1), new Vector2(84, -8), new Vector2(46, 20), new Vector2(0, 1));
                var tgi = tag.gameObject.AddComponent<Image>(); tgi.sprite = Art.Round; tgi.type = Image.Type.Sliced; tgi.pixelsPerUnitMultiplier = 3.2f; tgi.color = Teal; tgi.raycastTarget = false;
                Label(tag, "NEW", 12, Color.white);
                cardTitle = Label(Rect("Title", blockCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(136, -6), new Vector2(-146, 30), new Vector2(0, 1)), "Ice", 21, Ink); cardTitle.alignment = TextAlignmentOptions.MidlineLeft;
                cardText = Label(Rect("Text", blockCard, new Vector2(0, 0), new Vector2(1, 1), new Vector2(84, -16), new Vector2(-96, -40), new Vector2(0, 0.5f)), "Slippery. Takes 2 hits.", 15, Sub);
                cardText.alignment = TextAlignmentOptions.TopLeft; cardText.textWrappingMode = TextWrappingModes.Normal;
                LayoutCard();
                blockCard.gameObject.SetActive(false);
            }
        }

        // tutorial pointer: shows the player where to aim (position in the game's pixels, origin top-left)
        public void TutorialPointer(bool on, Vector2 gamePx)
        {
            if (!tutHand) return;
            if (on && !handOn) handT = 0;
            handOn = on; handTarget = gamePx;
            tutHand.gameObject.SetActive(on); tutRing.gameObject.SetActive(on);
        }
        Vector2 ToCanvas(Vector2 gamePx) { RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, new Vector2(gamePx.x + Game.ViewX, Screen.height - gamePx.y), uiCam, out var l); return l; }
        // the UI lives on the game camera, so it stays inside the portrait strip with the game (never over the side bars)
        Camera uiCam;
        public void FitTo(Camera cam)
        {
            var c = canvasRT ? canvasRT.GetComponent<Canvas>() : GetComponentInChildren<Canvas>(true);
            if (!c) return;
            uiCam = cam; c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1; c.sortingOrder = 32000;
        }

        // "new block" card: what a block does, shown the first time it appears
        // The "new block" card on one grid: 16 px padding, icon on the left, one text column holding the
        // NEW badge + title row and the description right under it, both starting at the same left edge.
        // Only used when the card is first made (or from the editor), so later hand edits in the scene stay.
        public void LayoutCard()
        {
            if (!blockCard) return;
            const float W = 340, H = 98, pad = 16, icon = 58, col = pad + icon + 14, row = 26;
            blockCard.sizeDelta = new Vector2(W, H);
            Outline(blockCard, 3, Teal);
            void Box(Transform t, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
            {
                var r = (RectTransform)t; r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
            }
            Box(blockCard.Find("Icon"), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(pad + icon / 2, 0), new Vector2(icon, icon));   // centre pivot: an upright post turns in place
            var badge = blockCard.Find("Badge");
            Box(badge, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(col, -pad - row / 2), new Vector2(42, 20));
            var bl = badge.GetComponentInChildren<TextMeshProUGUI>(); if (bl) { bl.fontSize = 11; bl.characterSpacing = 4; bl.alignment = TextAlignmentOptions.Center; }
            Box(blockCard.Find("Title"), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(col + 42 + 8, -pad - row / 2), new Vector2(-(col + 50 + pad), row));
            var tr = (RectTransform)blockCard.Find("Text");
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.pivot = new Vector2(0, 1);
            tr.offsetMin = new Vector2(col, pad - 2); tr.offsetMax = new Vector2(-pad, -(pad + row + 4));
            foreach (var lbl in new Component[] { cardTitle, cardText }) if (lbl) { var lr = (RectTransform)lbl.transform; lr.anchoredPosition = Vector2.zero; lr.sizeDelta = Vector2.zero; }   // text fills its box
            if (cardTitle) { cardTitle.fontSize = 21; cardTitle.alignment = TextAlignmentOptions.MidlineLeft; cardTitle.textWrappingMode = TextWrappingModes.NoWrap; }
            if (cardText) { cardText.fontSize = 15; cardText.lineSpacing = -8; cardText.alignment = TextAlignmentOptions.TopLeft; cardText.textWrappingMode = TextWrappingModes.Normal; cardText.overflowMode = TextOverflowModes.Overflow; }
        }

        public void BlockCard(Sprite icon, string title, string text, bool upright = false)
        {
            if (!blockCard) return;
            cardIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, upright ? 90 : 0);   // a post stands up
            cardIcon.sprite = icon; cardTitle.text = title; cardText.text = text; cardT = 0;
            // the card hugs its text: one line of description or two
            var tr = (RectTransform)cardText.transform.parent; float lineW = tr.rect.width > 1 ? tr.rect.width : 236;
            bool twoLines = cardText.GetPreferredValues(text).x > lineW;
            blockCard.sizeDelta = new Vector2(blockCard.sizeDelta.x, twoLines ? 98 : 78);
            blockCard.gameObject.SetActive(true); blockCard.localScale = Vector3.zero;
        }
        public void HideCard() { if (cardT < 4.6f) cardT = 4.6f; }

        // ---------------- loading screen ----------------
        // Full-screen key art (the logo is in the picture), a clay progress bar, the percent and a tip. Sits above everything.
        void BuildLoading()
        {
            var v = Rect("Loading", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            var back = v.gameObject.AddComponent<Image>(); back.color = Art.C("#1b1a3a");
            loadCg = v.gameObject.AddComponent<CanvasGroup>();
            var art = Img("Art", v, Art.Get("ui", "loading_bg"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540, 960));
            var fit = art.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 720f / 1280f;
            var bar = Rect("Bar", v, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(360, 34), new Vector2(0.5f, 0.5f));
            var bi = bar.gameObject.AddComponent<Image>(); bi.sprite = Art.Round; bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = 3.6f; bi.color = Ink; bi.raycastTarget = false;
            var track = Rect("Track", bar, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10, -10), new Vector2(0.5f, 0.5f));
            var ti = track.gameObject.AddComponent<Image>(); ti.sprite = Art.Round; ti.type = Image.Type.Sliced; ti.pixelsPerUnitMultiplier = 4.4f; ti.color = Art.C("#46406e"); ti.raycastTarget = false;
            loadFill = Rect("Fill", track, Vector2.zero, new Vector2(0.5f, 1), Vector2.zero, Vector2.zero, new Vector2(0, 0.5f));
            var fi = loadFill.gameObject.AddComponent<Image>(); fi.sprite = Art.Round; fi.type = Image.Type.Sliced; fi.pixelsPerUnitMultiplier = 4.4f; fi.color = Art.C("#ff962a"); fi.raycastTarget = false;
            var shine = Rect("Shine", loadFill, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -4), new Vector2(-10, 6), new Vector2(0.5f, 1));
            var si = shine.gameObject.AddComponent<Image>(); si.sprite = Art.Round; si.type = Image.Type.Sliced; si.pixelsPerUnitMultiplier = 8f; si.color = Art.C("#ffcd78"); si.raycastTarget = false;
            loadPct = Label(Rect("Percent", v, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(360, 30), new Vector2(0.5f, 0.5f)), "Loading... 0%", 22, Art.C("#fff8e8"));
            loadTip = Label(Rect("Tip", v, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(480, 26), new Vector2(0.5f, 0.5f)), "", 16, Art.C("#cdcdeb"));
            v.SetAsLastSibling(); SetVeil(loadCg, false);
        }

        [Serializable] class LogoInfo { public float w, h; public LogoLetter[] letters; }
        [Serializable] class LogoLetter { public int word; public float x, y, w, h; }
        // The title logo, one image per letter (back layer: outline + 3D side, front layer: face + gloss) so it can animate.
        void BuildLogo()
        {
            var ta = Resources.Load<TextAsset>("Art/logo/logo"); if (!ta) return;
            var info = JsonUtility.FromJson<LogoInfo>(ta.text);
            float k = 475f / info.w;
            logoRT = Rect("Logo", (RectTransform)loadCg.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(info.w * k, info.h * k), new Vector2(0.5f, 1));
            logoRT.SetSiblingIndex(2);
            var backs = Rect("Back", logoRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            var fronts = Rect("Front", logoRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            logoBack.Clear(); logoFront.Clear(); logoPos.Clear(); logoWord.Clear();
            for (int i = 0; i < info.letters.Length; i++)
            {
                var L = info.letters[i]; var size = new Vector2(L.w * k, L.h * k);
                var pos = new Vector2((L.x + L.w / 2) * k - info.w * k / 2, -(L.y + L.h / 2) * k);
                foreach (var (parent, list, suf) in new[] { (backs, logoBack, "_b"), (fronts, logoFront, "_f") })
                {
                    var im = Img("Letter" + (i + 1), parent, Art.Get("logo", "l" + i.ToString("00") + suf), new Vector2(0.5f, 1), pos, size);
                    list.Add(im.rectTransform);
                }
                logoPos.Add(pos); logoWord.Add(L.word);
            }
        }
        // letters drop in one by one with a squashy bounce, then sway in a gentle wave
        void AnimateLogo(float t)
        {
            if (!logoRT) return;
            for (int i = 0; i < logoPos.Count; i++)
            {
                float d = 0.05f + i * 0.035f + logoWord[i] * 0.06f, k = Mathf.Clamp01((t - d) / 0.35f);
                float drop = (1 - k) * (1 - k) * 140;
                float land = k >= 1 ? 0 : Mathf.Clamp01((k - 0.55f) / 0.45f);
                float squash = Mathf.Sin(land * Mathf.PI) * 0.22f;
                float idle = Mathf.Clamp01((t - d - 0.35f) / 0.4f);
                float wave = Mathf.Sin(t * 3.2f - i * 0.55f) * 5 * idle, rot = Mathf.Sin(t * 2.3f - i * 0.7f) * 2.5f * idle;
                var sc = k <= 0 ? Vector3.zero : new Vector3(Back(k, 0.2f, 1.4f) * (1 + squash), Back(k, 0.2f, 1.4f) * (1 - squash), 1);
                var p = logoPos[i] + new Vector2(0, drop + wave);
                foreach (var r in new[] { logoBack[i], logoFront[i] }) { r.anchoredPosition = p; r.localScale = sc; r.localRotation = Quaternion.Euler(0, 0, rot); }
            }
            logoRT.localScale = Vector3.one * (1 + Mathf.Sin(t * 1.8f) * 0.012f);
        }

        // Shows the loading screen for `seconds`; `done` runs while it is fully covering the game (load the level there).
        public void Loading(float seconds, Action done)
        {
            if (!loadCg) { done?.Invoke(); return; }
            loadDur = seconds; loadDone = done; loadT = 0;
            loadCg.transform.SetAsLastSibling(); SetVeil(loadCg, true); loadCg.alpha = 1;
            if (loadTip) loadTip.text = "Tip: " + Tips[UnityEngine.Random.Range(0, Tips.Length)];
            SetLoad(0);
        }
        void SetLoad(float p)
        {
            if (loadFill) loadFill.anchorMax = new Vector2(Mathf.Max(0.06f, p), 1);
            if (loadPct) loadPct.text = "Loading... " + Mathf.RoundToInt(p * 100) + "%";
        }
        void TickLoading(float dt)
        {
            if (loadT < 0 || !loadCg) return;
            loadT += Mathf.Min(dt, 0.1f);   // a long frame (scene load, editor stall) must not skip the screen
            AnimateLogo(loadT);
            float p = Mathf.Clamp01(loadT / loadDur); SetLoad(1 - (1 - p) * (1 - p));
            if (p >= 1 && loadDone != null) { var d = loadDone; loadDone = null; d(); }
            if (loadT > loadDur + 0.05f) loadCg.alpha = Mathf.Clamp01(1 - (loadT - loadDur - 0.05f) / 0.25f);
            if (loadT > loadDur + 0.3f) { loadT = -1; SetVeil(loadCg, false); }
        }

        // ---------------- finale: all levels done ----------------
        // Level start: the HUD's own level panel, big, over a soft dim of the scene; then it flies up into the HUD level box.
        void BuildLevelStart()
        {
            var root = Rect("LevelStart", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            lvStartCg = root.gameObject.AddComponent<CanvasGroup>(); lvStartCg.blocksRaycasts = false; lvStartCg.interactable = false; lvStartCg.alpha = 0;
            lvStartScrim = root.gameObject.AddComponent<Image>(); lvStartScrim.color = new Color(Ink.r, Ink.g, Ink.b, 0.45f); lvStartScrim.raycastTarget = false;
            lvStartCard = Rect("Card", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(290, 249), new Vector2(0.5f, 0.5f));
            var ci = lvStartCard.gameObject.AddComponent<Image>(); ci.sprite = Art.Get("ui", "hud_panel"); ci.raycastTarget = false;
            // the orange tab sits in the top 23% of the panel art, the cream window below it
            var tab = Label(Rect("Tab", lvStartCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -12), new Vector2(0, 50), new Vector2(0.5f, 1)), "LEVEL", 30, Color.white);
            tab.name = "Tab";
            lvStartNum = Label(Rect("Number", lvStartCard, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, -14), new Vector2(-70, -110), new Vector2(0.5f, 0.5f)), "1", 92, Ink);
            lvStartNum.name = "Number";
            lvStartPill = Rect("World", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -116), new Vector2(230, 52), new Vector2(0.5f, 0.5f));
            lvStartPillBg = lvStartPill.gameObject.AddComponent<Image>(); lvStartPillBg.sprite = Art.Round; lvStartPillBg.type = Image.Type.Sliced; lvStartPillBg.pixelsPerUnitMultiplier = 1f; lvStartPillBg.raycastTarget = false; lvStartPillBg.color = Teal;
            lvStartWorld = Label(lvStartPill, "Jungle Cliffs", 26, Color.white); lvStartWorld.name = "Name";
            root.SetSiblingIndex(Mathf.Max(0, (loadCg ? loadCg.transform.GetSiblingIndex() : canvasRT.childCount) - 1));
            root.gameObject.SetActive(false);
        }

        // While aiming: a strip on the bottom edge that cancels the shot when you let go in it.
        void BuildCancelStrip()
        {
            cancelRT = Rect("AimCancel", canvasRT, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 96), new Vector2(0.5f, 0));
            cancelBg = cancelRT.gameObject.AddComponent<Image>(); cancelBg.raycastTarget = false; cancelBg.color = new Color(Ink.r, Ink.g, Ink.b, 0);
            cancelText = Label(cancelRT, "Slide here to cancel", 22, Color.white); cancelText.name = "Text"; cancelText.alpha = 0;
            cancelRT.gameObject.SetActive(false);
        }
        public void AimCancel(bool aiming, bool inside) { cancelOn = aiming; cancelIn = inside; if (aiming && cancelRT && !cancelRT.gameObject.activeSelf) { cancelRT.gameObject.SetActive(true); cancelRT.SetAsLastSibling(); } }
        void TickCancel(float dt)
        {
            if (!cancelRT || !cancelRT.gameObject.activeSelf) return;
            cancelA = Mathf.MoveTowards(cancelA, cancelOn ? 1 : 0, dt / 0.15f);
            cancelHot = Mathf.MoveTowards(cancelHot, cancelIn ? 1 : 0, dt / 0.1f);
            var c = Color.Lerp(new Color(Ink.r, Ink.g, Ink.b, 0.55f), new Color(Coral.r, Coral.g, Coral.b, 0.92f), cancelHot);
            c.a *= cancelA; cancelBg.color = c;
            cancelText.text = cancelIn ? "Release to cancel" : "Slide here to cancel";
            cancelText.alpha = cancelA; cancelText.transform.localScale = Vector3.one * (1 + cancelHot * 0.08f);
            if (cancelA <= 0 && !cancelOn) cancelRT.gameObject.SetActive(false);
        }

        static string WorldName(string w) => w == "cliffs" ? "Jungle Cliffs" : w == "snow" ? "Snowy Peaks" : w == "canyon" ? "Desert Canyon" : w == "meadow" ? "Meadow" : w == "sunset" ? "Sunset" : "Candy";
        static Color WorldColor(string w) => Art.C(w == "cliffs" ? "#2f9a5c" : w == "snow" ? "#3a86d1" : w == "canyon" ? "#d9603a" : "#22b8a6");

        void TickLevelStart(float dt)
        {
            if (!lvStartCg || lvStartT >= LvStartLen) return;
            if (loadCg && loadCg.gameObject.activeSelf && loadCg.alpha > 0.6f) dt = 0;   // wait under the loading screen, play once it lifts
            lvStartT += Mathf.Min(dt, 0.05f); float t = lvStartT;
            // scrim in 0.2 s, out over the last 0.35 s
            lvStartCg.alpha = 1;
            float dim = t < 0.12f ? t / 0.12f : Mathf.Clamp01((LvStartLen - t) / 0.25f);
            lvStartScrim.color = new Color(Ink.r, Ink.g, Ink.b, 0.45f * dim);
            // card drops in with a springy scale, holds, then shrinks up toward the HUD level box
            float inK = Mathf.Clamp01(t / 0.26f), outK = Mathf.Clamp01((t - 0.7f) / 0.3f);
            float e = outK * outK;
            var top = new Vector2(-canvasRT.rect.width * 0.5f + 69, canvasRT.rect.height * 0.5f - 64);
            lvStartCard.anchoredPosition = Vector2.Lerp(new Vector2(0, 40 + (1 - inK) * (1 - inK) * 160), top, e);
            lvStartCard.localScale = Vector3.one * (Back(inK, 0.55f, 1.9f) * Mathf.Lerp(1, 0.42f, e));
            lvStartCard.localRotation = Quaternion.Euler(0, 0, (1 - inK) * 6);
            var cimg = lvStartCard.GetComponent<Image>(); var a = 1 - Mathf.Clamp01((outK - 0.7f) / 0.3f);
            cimg.color = new Color(1, 1, 1, a); lvStartNum.alpha = a; foreach (var tx in lvStartCard.GetComponentsInChildren<TextMeshProUGUI>()) tx.alpha = a;
            // world pill pops in just after the card, and leaves first
            float pIn = Mathf.Clamp01((t - 0.08f) / 0.2f), pOut = Mathf.Clamp01((t - 0.6f) / 0.15f);
            lvStartPill.localScale = Vector3.one * (pIn <= 0 ? 0 : Back(pIn, 0.4f, 2.2f)) * (1 - pOut * 0.3f);
            lvStartPillBg.color = new Color(lvStartPillBg.color.r, lvStartPillBg.color.g, lvStartPillBg.color.b, 1 - pOut); lvStartWorld.alpha = 1 - pOut;
            if (lvStartT >= LvStartLen) { lvStartCg.alpha = 0; lvStartCg.gameObject.SetActive(false); }
        }

        void BuildFinale()
        {
            finCg = Veil("Finale", out finCard, new Vector2(360, 330));
            Outline(finCard, 6, Art.C("#ffb020"));
            var stars = Rect("Stars", finCard, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 10), new Vector2(260, 100), new Vector2(0.5f, 0.5f));
            for (int i = 0; i < 3; i++) { finStars[i] = Img("Star" + (i + 1), stars, Art.Get("ui", "star_full"), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 80, i == 1 ? 12 : -6), Vector2.one * (i == 1 ? 96 : 74)); finStars[i].preserveAspect = true; }
            Label(Rect("Title", finCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -78), new Vector2(-20, 44), new Vector2(0.5f, 1)), "Congratulations!", 34, Ink);
            finText = Label(Rect("Text", finCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -128), new Vector2(-40, 90), new Vector2(0.5f, 1)), "You have completed all the levels!", 19, Sub);
            finText.textWrappingMode = TextWrappingModes.Normal;
            var row = Rect("Buttons", finCard, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(300, 56), new Vector2(0.5f, 0));
            finButton = Button(row, "Play again", Vector2.zero, 220, Teal, Color.white, true, out _);
        }

        public void ShowFinale(int levels, int stars)
        {
            if (!finCg) return;
            finText.text = "You have completed all " + levels + " levels!\n<b>" + stars + " / " + levels * 3 + "</b> stars";
            finCg.transform.SetAsLastSibling(); SetVeil(finCg, true); finCg.alpha = 0; finT = 0;
            for (int i = 0; i < 3; i++) finStars[i].transform.localScale = Vector3.zero;
        }
        void TickFinale(float dt)
        {
            if (finT < 0 || !finCg) return;
            finT += dt;
            finCg.alpha = Mathf.Clamp01(finT / 0.3f);
            finCard.localScale = Vector3.one * Back(Mathf.Clamp01(finT / 0.4f), 0.8f);
            for (int i = 0; i < 3; i++) finStars[i].transform.localScale = Vector3.one * Back(Mathf.Clamp01((finT - 0.3f - i * 0.2f) / 0.4f), 0, 2.2f);
            finStars[1].transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(finT * 2.4f) * 6);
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
            StyleEndCard();
        }

        static Sprite Icon(string n) => Art.Get("ui", "icon_" + n);
        static Sprite BallSprite => Icon("ball") ?? Art.Get("fx", "ball");

        // Candy icons in the top and bottom bars: a star on the level button, the arrow on restart and undo,
        // glossy cannonballs for the balls left. Used when the bars are first made (or from the editor), so
        // later hand edits in the scene stay.
        // HUD in the Royal Match pattern: the top holds information in labelled clay panels (level, the monsters to
        // topple, balls left), the bottom holds the two actions in the thumb zone. Restyles the existing scene objects
        // (references stay), so it is run once from the editor and later hand edits in the scene are kept.
        public void StyleHud()
        {
            if (!canvasRT) canvasRT = (RectTransform)GetComponentInChildren<Canvas>(true).transform;
            RectTransform Widget(RectTransform rt, string sprite, Vector2 anchor, Vector2 pos, Vector2 size)
            {
                if (!rt) return null;
                var lip = rt.parent.Find(rt.name + "Edge"); if (lip) lip.gameObject.SetActive(false);
                var sq = rt.GetComponent<Squish>(); if (sq) sq.edge = null;
                rt.SetParent(canvasRT, false);
                rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(anchor.x, anchor.y); rt.anchoredPosition = pos; rt.sizeDelta = size; rt.localScale = Vector3.one;
                var im = rt.GetComponent<Image>(); im.sprite = Art.Get("ui", sprite); im.type = Image.Type.Simple; im.color = Color.white; im.pixelsPerUnitMultiplier = 1; im.preserveAspect = false;
                return rt;
            }
            void At(RectTransform r, Vector2 centre, Vector2 size) { r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(centre.x, -centre.y); r.sizeDelta = size; r.localScale = Vector3.one; }
            TextMeshProUGUI Text(RectTransform parent, string name, TextMeshProUGUI t, string txt, float size, Color c, Vector2 centre, Vector2 box)
            {
                if (!t) { var e = parent.Find(name); t = e ? e.GetComponent<TextMeshProUGUI>() : null; }
                if (!t) { t = Label(parent, txt, size, c); t.name = name; }
                t.text = txt; t.fontSize = size; t.color = c; t.alignment = TextAlignmentOptions.Center; t.enableAutoSizing = false;
                At(t.rectTransform, centre, box); return t;
            }
            Image Pic(RectTransform parent, string name, Sprite sp, Vector2 centre, float size)
            {
                var e = parent.Find(name); var im = e ? e.GetComponent<Image>() : Img(name, parent, sp, Vector2.zero, Vector2.zero, Vector2.one);
                im.sprite = sp; im.preserveAspect = true; im.raycastTarget = false; im.color = Color.white; im.gameObject.SetActive(true);
                At(im.rectTransform, centre, new Vector2(size, size)); return im;
            }
            var white = Color.white;
            // level
            if (levelButton)
            {
                var p = Widget((RectTransform)levelButton.transform, "hud_panel", new Vector2(0, 1), new Vector2(6, -9), new Vector2(126, 109));
                var ic = p.Find("Icon"); if (ic) ic.gameObject.SetActive(false);
                Text(p, "Tab", null, "LEVEL", 14, white, new Vector2(63, 19), new Vector2(75, 22));
                lvText = Text(p, "Text", lvText, "1", 31, Ink, new Vector2(63, 57), new Vector2(86, 41));
            }
            // goal: the monsters to topple
            if (monPill)
            {
                var p = Widget(monPill, "hud_goal", new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(166, 124));
                Pic(p, "Icon", Art.Get("monsters", "mon_green"), new Vector2(61, 65), 48);
                Text(p, "Tab", null, "TOPPLE", 14, white, new Vector2(83, 19), new Vector2(85, 22));
                monText = Text(p, "Text", monText, "×3", 30, Ink, new Vector2(112, 66), new Vector2(64, 40));
            }
            // balls left
            if (ballsRow)
            {
                var p = Widget(ballsRow, "hud_panel", new Vector2(1, 1), new Vector2(-6, -9), new Vector2(126, 109));
                foreach (var b in ballIcons) if (b) b.gameObject.SetActive(false);
                Pic(p, "BallIcon", BallSprite, new Vector2(44, 58), 29);
                Text(p, "Tab", null, "BALLS", 14, white, new Vector2(63, 19), new Vector2(75, 22));
                ballText = Text(p, "Count", ballText, "3", 31, Ink, new Vector2(80, 57), new Vector2(50, 41));
            }
            // actions, bottom corners
            if (restartButton)
            {
                var p = Widget((RectTransform)restartButton.transform, "hud_btn", new Vector2(0, 0), new Vector2(11, 13), new Vector2(90, 107));
                Pic(p, "Icon", Art.Get("ui", "hud_restart"), new Vector2(45, 54), 39);
            }
            if (undoBtn)
            {
                var p = Widget((RectTransform)undoBtn.transform, "hud_btn", new Vector2(1, 0), new Vector2(-11, 13), new Vector2(90, 107));
                foreach (var t in p.GetComponentsInChildren<TextMeshProUGUI>(true)) t.gameObject.SetActive(false);
                Pic(p, "Icon", Art.Get("ui", "hud_undo"), new Vector2(45, 54), 39);
            }
            var coach = canvasRT.Find("Coach") as RectTransform; if (coach) coach.anchoredPosition = new Vector2(0, -126);
        }

        // Candy-sticker card: a thick outline (teal for a win, coral for a loss) round a white fill, stars
        // bursting over the top edge, chunky buttons with a pressed lip. Used when the card is first made
        // (or from the editor); ShowEnd only swaps the outline colour and the height.
        public void StyleEndCard()
        {
            if (!endCard) return;
            Outline(endCard, 5, Teal);
            endCard.sizeDelta = new Vector2(320, 214);
            var stars = (RectTransform)endStars[0].transform.parent;
            stars.anchorMin = stars.anchorMax = new Vector2(0.5f, 1); stars.pivot = new Vector2(0.5f, 0.5f); stars.anchoredPosition = new Vector2(0, 6); stars.sizeDelta = new Vector2(230, 90);
            for (int i = 0; i < 3; i++)
            {
                var r = endStars[i].rectTransform; bool mid = i == 1;
                r.anchoredPosition = new Vector2((i - 1) * 66, mid ? 8 : -4); r.sizeDelta = Vector2.one * (mid ? 78 : 60);
            }
            endTitle.fontSize = 30; endText.fontSize = 16;
            ((RectTransform)endTitle.transform.parent).sizeDelta = new Vector2(-30, 40);
            ((RectTransform)endText.transform.parent).sizeDelta = new Vector2(-36, 26);
            winButtons.anchoredPosition = loseButtons.anchoredPosition = new Vector2(0, 24);
            if (retryButton)
            {
                retryButton.GetComponent<Image>().color = Coral;
                var edge = loseButtons.Find("RetryEdge"); if (edge) edge.GetComponent<Image>().color = CoralEdge;
            }
        }

        // a card's own image becomes its outline colour, with a white "Fill" just inside it, behind the content
        void Outline(RectTransform card, float width, Color col)
        {
            var img = card.GetComponent<Image>(); if (img) img.color = col;
            var fill = card.Find("Fill") as RectTransform;
            if (!fill)
            {
                fill = Rect("Fill", card, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
                var fi = fill.gameObject.AddComponent<Image>(); fi.sprite = Art.Round; fi.type = Image.Type.Sliced; fi.raycastTarget = false;
                fi.pixelsPerUnitMultiplier = img ? img.pixelsPerUnitMultiplier * 1.15f : 1.2f; fi.color = Color.white;
            }
            fill.SetAsFirstSibling(); fill.offsetMin = new Vector2(width, width); fill.offsetMax = new Vector2(-width, -width);
        }

        public void ShowEnd(bool win, string title, string text, int stars, bool hasNext)
        {
            endWin = win; endStarCount = stars; this.hasNext = hasNext;
            winButtons.gameObject.SetActive(win); loseButtons.gameObject.SetActive(!win);
            if (nextLabel) nextLabel.text = hasNext ? "Next" : "Levels";
            endCard.sizeDelta = new Vector2(endCard.sizeDelta.x, win ? 214 : 186);
            var outline = endCard.GetComponent<Image>(); if (outline) outline.color = win ? Teal : Coral;
            endStars[0].transform.parent.gameObject.SetActive(win);
            ((RectTransform)endTitle.transform.parent).anchoredPosition = new Vector2(0, win ? -50 : -30);
            ((RectTransform)endText.transform.parent).anchoredPosition = new Vector2(0, win ? -92 : -72);
            endTitle.text = title; endText.text = text;
            for (int i = 0; i < 3; i++) { endStars[i].sprite = Art.Get("ui", i < stars ? "star_full" : "star_empty"); endStars[i].color = Color.white; endStars[i].preserveAspect = true; endStars[i].transform.localScale = Vector3.zero; }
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
            for (int s = 0; s < 3; s++) Img("Star" + (s + 1), (RectTransform)b.transform, Art.Get("ui", "star_full"), new Vector2(0.5f, 0), new Vector2((s - 1) * 15, 13), new Vector2(14, 14)).gameObject.SetActive(false);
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
                Color world = all[i].world == "cliffs" ? Art.C("#dfe4f7") : all[i].world == "snow" ? Art.C("#e2f3fb") : all[i].world == "canyon" ? Art.C("#fbe3dc") : all[i].world == "meadow" ? Art.C("#e3f6dc") : all[i].world == "sunset" ? Art.C("#ffe6d2") : Art.C("#ffe1ef");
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
            bool panels = ballText;
            lvText.text = panels ? (lv + 1).ToString() : "Level " + (lv + 1);
            monText.text = (panels ? "×" : "× ") + monsters;
            if (panels)
            {
                ballText.text = balls.ToString();
                if (lastBalls >= 0 && balls != lastBalls) ballBumpT = 0;
                foreach (var b in ballIcons) if (b) b.gameObject.SetActive(false);
                if (lastMon >= 0 && monsters != lastMon) bumpT = 0;
                lastMon = monsters; lastBalls = balls;
                if (undoBtn) undoBtn.interactable = true;
                return;
            }
            while (ballIcons.Count < maxBalls) { var b = Img("Ball", ballsRow, BallSprite, new Vector2(0, 0.5f), Vector2.zero, new Vector2(24, 24)); b.preserveAspect = true; ballIcons.Add(b); }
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
            ballsRow.sizeDelta = new Vector2(24 + maxBalls * 30 - 6, ballsRow.sizeDelta.y);
            var lip = ballsRow.parent.Find(ballsRow.name + "Edge") as RectTransform; if (lip) lip.sizeDelta = ballsRow.sizeDelta;   // the lip grows with the pill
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
            if (lvStartCg)
            {
                if (introCg) { introCg.alpha = 0; introT = 9; }
                lvStartNum.text = n.ToString(); lvStartWorld.text = WorldName(world);
                lvStartPillBg.color = WorldColor(world);
                lvStartPill.sizeDelta = new Vector2(lvStartWorld.GetPreferredValues(lvStartWorld.text, 2000, 60).x + 56, 52);
                lvStartCg.gameObject.SetActive(true); lvStartCg.transform.SetAsLastSibling();
                if (loadCg && loadCg.gameObject.activeSelf) loadCg.transform.SetAsLastSibling();
                lvStartT = 0; TickLevelStart(0);
                return;
            }
            introText.text = "Level " + n; introSub.text = WorldName(world);
            introT = 0;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            TickLoading(dt); TickFinale(dt);
            if (handOn && tutHand)
            {
                // the pointer travels from the cannon to the block, presses, and fades; the ring on the block pulses
                handT = (handT + dt) % 1.8f; var to = ToCanvas(handTarget); var from = ToCanvas(new Vector2(Game.ViewW / 2f, Screen.height * 0.8f));
                float mv = Mathf.SmoothStep(0, 1, Mathf.Clamp01(handT / 0.8f));
                tutHand.anchoredPosition = Vector2.Lerp(from, to, mv) + new Vector2(18, -22);
                float press = handT > 0.85f && handT < 1.25f ? 0.82f : 1f;
                tutHand.localScale = Vector3.one * press;
                var hc = tutHand.GetComponent<Image>(); float a = handT > 1.45f ? Mathf.Clamp01((1.8f - handT) / 0.35f) : Mathf.Clamp01(handT / 0.15f);
                foreach (var im in tutHand.GetComponentsInChildren<Image>()) { var c = im.color; c.a = (im == hc ? 0.45f : 0.95f) * a; im.color = c; }
                tutRing.anchoredPosition = to;
                float p = (Time.unscaledTime % 1f); tutRing.localScale = Vector3.one * (0.8f + p * 0.5f);
                var rc = tutRing.GetComponent<Image>(); var col = rc.color; col.a = 1 - p; rc.color = col;
            }
            if (blockCard && cardT < 5)
            {
                cardT += dt;
                float k = cardT < 0.35f ? Back(cardT / 0.35f, 0, 1.8f) : cardT > 4.6f ? Mathf.Clamp01((5f - cardT) / 0.4f) : 1;
                blockCard.localScale = Vector3.one * k;
                if (cardT >= 5) blockCard.gameObject.SetActive(false);
            }
            TickLevelStart(dt); TickCancel(dt);
            coachA = Mathf.MoveTowards(coachA, IntroPlaying ? 0 : coachWant, dt / 0.35f);   // tips wait until the level banner has gone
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
            bumpT += dt; ballBumpT += dt;
            if (ballText && ballsRow) ballsRow.localScale = Vector3.one * (ballBumpT < 0.35f ? 1 + Mathf.Sin(ballBumpT / 0.35f * Mathf.PI) * 0.1f : 1);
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

