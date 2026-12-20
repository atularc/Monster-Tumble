using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MonsterTower
{
    // The whole game screen. Layout, cannon, ball and effects work in screen pixels (y down) exactly like the web
    // prototype, then convert to world units (1 unit = 1 grid cell) for drawing.
    public partial class Game : MonoBehaviour
    {
        public static Game I;
        Camera cam; Sfx sfx; Ui ui;
        Board board; LevelDef LV; int lvIndex;
        readonly Dictionary<int, View> views = new Dictionary<int, View>();
        readonly Dictionary<int, int> monOrd = new Dictionary<int, int>();
        string[] monsterKinds;

        // layout (pixels, origin top-left)
        float W, H, GW, S, cx, pivotY, groundY, topY, cell = 60;
        // state
        int balls, shotsFired, offThisShot; bool ended, pointerDown; float sinceShot = 9, sinceOff = 9, calmT, laughT, shake, slowT, hitstop, recoil, cannonAng, t;
        Vector2? aim; Ball ball; bool cheer;
        readonly Stack<(Board.Snap[] snap, int balls, int shots)> undo = new Stack<(Board.Snap[], int, int)>();

        // scene objects: these live in the scene (made once by Monster Tower > 3. Add missing scene objects) and can be edited there.
        // The code only swaps the world's pictures per level and places them for the screen size.
        [Header("Scene objects")]
        [SerializeField] SpriteRenderer bg; [SerializeField] SpriteRenderer island, islandShadow, cannonShadow, cannon, ballR, reticle;
        [SerializeField] List<SpriteRenderer> dots = new List<SpriteRenderer>();
        [Header("Layout (in 540x960 screen pixels)")]
        [Tooltip("How far the cannon's mouth sits above the bottom of the screen")] public float cannonFromBottom = 175;
        [Tooltip("Cannon width")] public float cannonWidth = 330;
        [Tooltip("How far the island's top sits above the bottom of the screen")] public float groundFromBottom = 338;
        [Tooltip("How much of the screen width the widest fortress may use")] [Range(0.5f, 1f)] public float fortressWidth = 0.96f;
        readonly List<Particle> parts = new List<Particle>(); readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();

        class View { public SpriteRenderer sr; public Transform tr; public string state = "idle"; public float dizzy, pop = 0.5f, punch, flash, intro = 1; public string kind; public Vector3 baseScale = Vector3.one, basePos; }
        class Ball { public float x0, y0, x1, y1, x, y, arc, t, dur, r = 1, vx, vy; public bool miss, bounce; }
        class Particle { public SpriteRenderer sr; public Sprite sp; public int k; public float x, y, vx, vy, rot, vr, life, max, size, w, h; public bool light; public Color c; }
        const int Chip = 0, Puff = 1, Spark = 2, StarP = 3, RingP = 4, Shard = 5, Trail = 6;
        Material flashMat; MaterialPropertyBlock mpb; float zoomPunch, trailT;

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            cam = Camera.main;
            sfx = GetComponent<Sfx>(); if (!sfx) sfx = gameObject.AddComponent<Sfx>();
            ui = GetComponent<Ui>(); if (!ui) ui = gameObject.AddComponent<Ui>();
            if (!bg) { Debug.LogWarning("[MT] Scene objects missing: run Monster Tower > 3. Add missing scene objects. Using temporary ones."); AddMissingSceneObjects(); }
            var fs = Resources.Load<Shader>("SpriteFlash"); if (fs) flashMat = new Material(fs); mpb = new MaterialPropertyBlock();
            if (flashMat) cannon.sharedMaterial = flashMat;
        }

        // Makes only the scene objects that are not there yet; never touches ones that exist. Used by the editor tool.
        public void AddMissingSceneObjects()
        {
            SpriteRenderer Make(ref SpriteRenderer f, string name, int order, Sprite sp) { if (!f) { f = NewSR(name, order); f.sprite = sp; } return f; }
            Make(ref bg, "Background", -100, Art.Get("world", "bg_candy"));
            Make(ref islandShadow, "IslandShadow", -60, Art.Shadow);
            Make(ref island, "Island", -50, Art.Get("world", "island_candy"));
            Make(ref cannonShadow, "CannonShadow", 19990, Art.Shadow);
            Make(ref cannon, "Cannon", 20000, Art.Get("world", "cannon"));
            Make(ref ballR, "Ball", 23000, Art.Get("fx", "ball"));
            Make(ref reticle, "Reticle", 22000, Art.Reticle);
            dots.RemoveAll(d => !d);
            if (dots.Count == 0) { var aim = new GameObject("AimDots").transform; aim.SetParent(transform, false); for (int i = 0; i < 13; i++) { var d = NewSR("AimDot" + (i + 1), 21000); d.transform.SetParent(aim, false); d.sprite = Art.Circle; dots.Add(d); } }
            if (!GetComponent<Sfx>()) gameObject.AddComponent<Sfx>();
            if (!GetComponent<Ui>()) gameObject.AddComponent<Ui>();
        }

        void Start()
        {
            ui.Build(this);
            int last = PlayerPrefs.GetInt("mt_lv", 0);
            LoadLevel(Mathf.Clamp(last, 0, Levels.All.Length - 1));
            ui.Loading(1.6f, null);   // game opens on the loading screen; the level is ready underneath
            Qa.MaybeStart();          // test mode only when the address has ?stress
        }

        [ContextMenu("Clear Prefrs")]
        public void ClearPrefs()
        {
            PlayerPrefs.DeleteAll();
        }

        static int RowOrder(float y) => 1000 + Mathf.RoundToInt(y * 10) * 20;

        SpriteRenderer NewSR(string name, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sortingOrder = order; return sr;
        }

        // ---------------- levels ----------------
        public int LevelIndex => lvIndex;
        public int LevelCount => Levels.All.Length;
        public static int StarsOf(int i) => PlayerPrefs.GetInt("mt_s" + i, 0);
        public static bool Unlocked(int i) => i == 0 || StarsOf(i - 1) > 0 || StarsOf(i) > 0;

        public void LoadLevel(int i)
        {
            lvIndex = (i + Levels.All.Length) % Levels.All.Length;
            LV = Levels.All[lvIndex];
            PlayerPrefs.SetInt("mt_lv", lvIndex);
            board?.Dispose();
            board = Hook(new Board(LV.codes, transform));
            undo.Clear();
            BuildViews(true); BuildMons(true); cheer = false;
            lastAim = null; touchAiming = false; pointerDown = false;
            balls = LV.balls; shotsFired = 0; ball = null; aim = null; ended = false; lostOut = false; sinceShot = 9; offThisShot = 0; laughT = 0;
            ClearParticles();
            Layout();
            ui.HideEnd(); ui.Refresh(lvIndex, board.MonstersLeft, balls, LV.balls);
            ui.Intro(lvIndex + 1, LV.world);
            Tutorial();
        }

        // ---------------- tutorial ----------------
        int tutStep; float cardDelay = -1; string cardKey;
        static bool Seen(string k) => PlayerPrefs.GetInt("mt_t_" + k, 0) == 1;
        static void MarkSeen(string k) { PlayerPrefs.SetInt("mt_t_" + k, 1); PlayerPrefs.Save(); }
        static readonly (string key, string art, string title, string text)[] BlockInfo =
        {
            ("W", "wood", "Wood", "Breaks in 1 hit."),
            ("P", "plank", "Post", "Tall and thin. Break it or tip it, and what stands on it falls."),
            ("I", "ice", "Ice", "Slippery. Takes 2 hits."),
            ("S", "stone", "Stone", "Heavy and tough. Takes 3 hits."),
            ("T", "tnt", "TNT", "Explodes and blasts things away."),
            ("X", "steel", "Steel", "Unbreakable. Balls bounce off it."),
            ("J", "jelly", "Jelly", "Soft and wobbly. Breaks in 1 hit."),
            ("B", "barrel", "Barrel", "Rolls away when knocked loose."),
        };
        void Tutorial()
        {
            tutStep = 0; cardDelay = -1; ui.TutorialPointer(false, Vector2.zero);
            string tip = LV.tip;
            if (lvIndex == 0 && !Seen("aim"))
            {
                tutStep = 1;
                tip = "Shoot the BLOCKS, not the monsters. Drag anywhere to aim, let go to fire!";
                MarkSeen("card_W");          // level 1 teaches wood itself
            }
            else if (lvIndex == 1 && !Seen("plan")) { tip = "This one needs 2 shots. Look first: which blocks hold the monsters up?"; MarkSeen("plan"); }
            else if (!Seen("undo") && lvIndex >= 2) { tip = "Wasted a shot? Undo takes it back."; MarkSeen("undo"); }
            ui.Coach(tip);
            // the first block type in this level that the player hasn't met yet gets a card
            foreach (var b in BlockInfo)
            {
                bool here = false;
                foreach (var it in board.items) if (it.t != 'M' && (b.key == "P" ? it.vert && it.t == 'W' : it.t.ToString() == b.key && !(it.vert && it.t == 'W'))) { here = true; break; }
                if (here && !Seen("card_" + b.key)) { cardKey = b.key; cardDelay = 1.2f; break; }   // after the level banner
            }
        }
        void TutorialTick(float dt)
        {
            if (cardDelay >= 0 && (cardDelay -= dt) < 0)
                foreach (var b in BlockInfo) if (b.key == cardKey) { ui.BlockCard(Art.Get("blocks", b.art), b.title, b.text, b.key == "P"); MarkSeen("card_" + b.key); }
            if (tutStep == 1)
            {
                bool show = ball == null && !ended && !ui.Blocking;
                Vector2 tgt = Vector2.zero;
                if (show) { var sol = LV.solution.Split(','); var it = board.items[int.Parse(sol[0].Substring(1))]; if (it.alive && !it.off && it.rb) tgt = P(it.rb.position); else show = false; }
                ui.TutorialPointer(show, tgt);
            }
        }
        void TutorialFired() { if (tutStep == 1) { tutStep = 2; ui.TutorialPointer(false, Vector2.zero); } ui.HideCard(); }
        void TutorialBounce() { if (!Seen("monhit")) { ui.Coach("Balls bounce off monsters. Hit the blocks under them!"); MarkSeen("monhit"); } }
        void TutorialWon() { if (lvIndex == 0) MarkSeen("aim"); }
        public static void ResetTutorial() { foreach (var k in new[] { "aim", "plan", "undo", "monhit" }) PlayerPrefs.DeleteKey("mt_t_" + k); foreach (var b in BlockInfo) PlayerPrefs.DeleteKey("mt_t_card_" + b.key); }

        Board Hook(Board b)
        {
            b.OnRemove = (it, why) =>
            {
                var p = P(it.rb.position);
                if (why == "break" || why == "blast")
                {
                    if (views.TryGetValue(it.id, out var bv)) Shards(it, bv, p);
                    Chips(p.x, p.y, it.w * cell, Art.Chips(it.t), why == "blast" ? 5 : 7);
                    Puffs(p.x, p.y, 6, new Color(1, 1, 1, 0.9f), 14 * S);
                    Nudge(it.rb.position, 2.6f, 0.8f);
                    if (why == "break") sfx.Play(it.t == 'I' ? "ice" : it.t == 'J' ? "boing" : "wood");
                }
            };
            b.OnBoom = (it, c) => { var p = P(c); Boom(p.x, p.y); };
            b.OnOff = it =>
            {
                MonFallOff(it);
                if (it.t == 'M') { offThisShot++; sinceOff = 0; ui.Bump(); sfx.Play("squeal" + Mathf.Min(4, offThisShot - 1)); ui.Refresh(lvIndex, board.MonstersLeft, balls, LV.balls); }
                if (it.t == 'F') sfx.Play("quack");
            };
            b.OnStumble = it => { if (mons.TryGetValue(it.id, out var m)) m.dizzy = Mathf.Max(m.dizzy, 1.2f); };
            return b;
        }

        void BuildViews(bool fresh)
        {
            views.Clear(); monOrd.Clear();
            int k = 0;
            foreach (var it in board.items) if (it.t == 'M') monOrd[it.id] = k++;
            // a different mix of monsters on every level, never the same one twice on a level
            int n = Art.Monsters.Length;
            monsterKinds = (string[])Art.Monsters.Clone();
            var rng = new System.Random(lvIndex * 31 + 7);          // fixed per level: the same faces every time you play it
            for (int i = n - 1; i > 0; i--) { int j = rng.Next(i + 1); (monsterKinds[i], monsterKinds[j]) = (monsterKinds[j], monsterKinds[i]); }
            foreach (var it in board.items)
            {
                if (!it.alive || Cfg.Living(it.t)) continue;      // monsters and the duck are acted by Monsters.cs
                var go = new GameObject("view"); go.transform.SetParent(it.go.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                if (flashMat) sr.sharedMaterial = flashMat;
                var ip = it.rb.position;
                // the tower builds itself bottom-up, left to right, monsters last
                var v = new View { sr = sr, tr = go.transform, pop = 0, intro = fresh ? -(ip.y * 0.09f + ip.x * 0.015f + (Cfg.Living(it.t) ? 0.18f : 0)) : 1 };
                if (it.t == 'M') v.kind = monsterKinds[monOrd[it.id] % n];
                views[it.id] = v;
                StyleView(it, v);
            }
        }

        void StyleView(Item it, View v)
        {
            if (Cfg.Living(it.t)) return;   // posed every frame
            var sp = Art.Block(it); v.sr.sprite = sp;
            if (!sp) return;
            float w = it.t == 'B' ? 1.04f : it.w * 1.05f, h = it.t == 'B' ? 1.04f : it.h * 1.13f;
            float yOff = it.t == 'B' ? 0 : -it.h / 2 - it.h * 0.02f + h / 2;
            if (it.vert && sp.border.x > 0)
            {
                // a post is the plank stood on end: drawn along its length, turned upright
                v.sr.drawMode = SpriteDrawMode.Sliced; v.sr.size = new Vector2(it.h * 1.03f, it.w * 1.35f); v.tr.localScale = Vector3.one;
                v.tr.localRotation = Quaternion.Euler(0, 0, 90); yOff = 0;
            }
            else if (it.Long && sp.border.x > 0)
            {
                v.sr.drawMode = SpriteDrawMode.Sliced; v.sr.size = new Vector2(w, h); v.tr.localScale = Vector3.one;
            }
            else
            {
                v.sr.drawMode = SpriteDrawMode.Simple;
                var b = sp.bounds.size; v.tr.localScale = new Vector3(w / b.x, h / b.y, 1);
            }
            v.tr.localPosition = new Vector3(0, yOff, 0);
            v.baseScale = v.tr.localScale; v.basePos = v.tr.localPosition;
        }

        // nearby blocks and monsters jolt when something breaks or explodes next to them
        void Nudge(Vector2 at, float radius, float amount)
        {
            foreach (var o in board.items)
            {
                if (!o.alive || Cfg.Living(o.t) || !views.TryGetValue(o.id, out var v)) continue;
                float d = Vector2.Distance(o.rb.position, at);
                if (d < radius) v.punch = Mathf.Max(v.punch, amount * (1 - d / radius) + 0.25f);
            }
            foreach (var o in board.items)
            {
                if (!o.alive || !Cfg.Living(o.t)) continue;
                float d = Vector2.Distance(o.rb.position, at);
                if (d < radius) MonJolt(o, amount * (1 - d / radius) + 0.2f);
            }
        }

        // ---------------- layout ----------------
        // The game is portrait. On a wider screen (CrazyGames' player, a desktop, a phone on its side) it draws into a centred
        // portrait strip and a second camera paints dark bars at the sides, so nothing ever stretches. W/H are the strip's size.
        public const float MaxAspect = 0.62f;
        public static float ViewX, ViewW, ViewH;     // the strip in screen pixels
        int screenW, screenH; Camera barsCam;
        void Layout()
        {
            screenW = Screen.width; screenH = Screen.height;
            float vw = Mathf.Min(screenW, Mathf.Round(screenH * MaxAspect)), vx = Mathf.Floor((screenW - vw) / 2);
            cam.rect = new Rect(vx / screenW, 0, vw / screenW, 1);
            if (!barsCam && vx > 0)
            {
                barsCam = new GameObject("SideBars").AddComponent<Camera>();
                barsCam.depth = cam.depth - 1; barsCam.cullingMask = 0; barsCam.clearFlags = CameraClearFlags.SolidColor;
                barsCam.backgroundColor = new Color32(0x1b, 0x1a, 0x3a, 0xff); barsCam.orthographic = true;
            }
            if (barsCam) barsCam.enabled = vx > 0;
            ViewX = vx; ViewW = vw; ViewH = screenH;
            Qa.Report($"layout screen={screenW}x{screenH} strip x={vx} w={vw} camPx={cam.pixelRect}");
            ui.FitTo(cam);
            W = vw; H = screenH;
            GW = Mathf.Min(W, H * 0.62f); S = GW / 420f; cx = W / 2;
            pivotY = H - cannonFromBottom * S;                                      // the cannon's mouth: the cannon sits on the bottom edge, seen from behind
            groundY = Mathf.Min(H * 0.6f, H - groundFromBottom * S);           // the tower stands mid-screen with open ground before the cannon
            topY = 118 * S;
            float span = board.half * 2 + 0.4f;
            cell = Mathf.Min(GW * fortressWidth / span, (groundY - topY) / (board.rows + 0.6f), 80 * S);
            cam.orthographic = true;
            cam.orthographicSize = H / (2 * cell);
            // world for the island, background and cannon
            var th = Theme(LV.world);
            var bgs = Art.Get("world", "bg_" + LV.world); bg.sprite = bgs;
            if (bgs)
            {
                float iw = bgs.rect.width, ih = bgs.rect.height, k = Mathf.Max(W / iw, H / ih), hz = Mathf.Min(groundY - 40 * S, H * 0.4f);
                float top = Mathf.Min(0, Mathf.Max(H - ih * k, hz - th.hz * ih * k));
                Place(bg, new Vector2(cx, top + ih * k / 2), iw * k, ih * k);
            }
            var isl = Art.Get("world", "island_" + LV.world); island.sprite = isl;
            if (isl)
            {
                float w = board.half * 2 / th.span, h = w * isl.rect.height / isl.rect.width;
                island.transform.position = new Vector3(board.cols / 2f, th.top * h - h / 2, 0);
                island.transform.localScale = new Vector3(w / isl.bounds.size.x, h / isl.bounds.size.y, 1);
            }
            islandShadow.color = new Color(th.shadow.r, th.shadow.g, th.shadow.b, th.noShadow ? 0 : 0.3f);   // a cliff rises from below: no floating shadow
            // the cannon stands in the world: a soft shadow on the ground and a touch of the world's light
            cannonShadow.color = new Color(th.shadow.r * 0.5f, th.shadow.g * 0.5f, th.shadow.b * 0.5f, 0.55f);
            cannon.color = Color.Lerp(Color.white, Color.Lerp(th.shadow, Color.white, 0.55f), 0.22f);
            islandShadow.transform.position = new Vector3(board.cols / 2f, Cfg.Ground, 0);
            islandShadow.transform.localScale = new Vector3(board.half * 2 * 1.05f / Art.Shadow.bounds.size.x, 0.5f / Art.Shadow.bounds.size.y, 1);
        }

        struct ThemeInfo { public float hz, top, span; public Color shadow; public bool noShadow; }
        static ThemeInfo Theme(string w) => w switch
        {
            "meadow" => new ThemeInfo { hz = 0.5f, top = 0.2f, span = 0.9f, shadow = Art.C("#1e5a1e") },
            "sunset" => new ThemeInfo { hz = 0.5f, top = 0.2f, span = 0.9f, shadow = Art.C("#6e3c14") },
            "canyon" => new ThemeInfo { hz = 0.42f, top = 0.13f, span = 0.9f, shadow = Art.C("#5a2a3c"), noShadow = true },
            "snow" => new ThemeInfo { hz = 0.42f, top = 0.097f, span = 0.92f, shadow = Art.C("#1e3c5a"), noShadow = true },
            "cliffs" => new ThemeInfo { hz = 0.42f, top = 0.075f, span = 0.92f, shadow = Art.C("#1e2a50"), noShadow = true },
            _ => new ThemeInfo { hz = 0.5f, top = 0.2f, span = 0.9f, shadow = Art.C("#783c6e") },
        };

        // pixels (top-left origin) <-> world
        Vector2 Wd(float px, float py) => new Vector2(board.cols / 2f + (px - cx) / cell, (groundY - py) / cell);
        Vector2 P(Vector2 w) => new Vector2(cx + (w.x - board.cols / 2f) * cell, groundY - w.y * cell);
        void Place(SpriteRenderer sr, Vector2 px, float wpx, float hpx)
        {
            sr.transform.position = Wd(px.x, px.y);
            var b = sr.sprite.bounds.size; sr.transform.localScale = new Vector3(wpx / cell / b.x, hpx / cell / b.y, 1);
            sr.transform.rotation = Quaternion.identity;
        }

        // ---------------- input: aim anywhere, release to fire ----------------
        void HandleInput()
        {
            if (ended || ui.Blocking) { pointerDown = false; if (touchAiming) { touchAiming = false; aimFinger = -1; aim = null; } ui.AimCancel(false, false); return; }
#if UNITY_EDITOR
            if (debugAim.HasValue) { aim = debugAim; return; }
#endif
            bool touch = Input.touchCount > 0 || touchAiming || TestTouch.HasValue;
            if (touch) { TouchInput(); return; }
            Vector2 pos = Input.mousePosition; pos.x -= ViewX; bool down = Input.GetMouseButtonDown(0), up = Input.GetMouseButtonUp(0);
            if (down && EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return;
            float px = pos.x, py = H - pos.y;
            if (down) { if (py < 70 * S) return; pointerDown = true; ui.AudioUnlock(); }
            // mouse: the target follows the cursor (it never covers the view); release fires, release in the cancel strip or press Esc / right button to cancel
            if (pointerDown && (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))) { pointerDown = false; aim = null; ui.AimCancel(false, false); return; }
            bool canHover = Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.IPhonePlayer && !Input.touchSupported;
            if (pointerDown || canHover) aim = ClampAim(new Vector2(px, py));
            bool inCancel = pointerDown && py > H - CancelStrip * S;
            ui.AimCancel(pointerDown, inCancel);
            if (up && pointerDown)
            {
                pointerDown = false; ui.AimCancel(false, false);
                if (!inCancel && balls > 0 && ball == null && aim.HasValue) { lastAim = aim; Fire(aim.Value.x, aim.Value.y); }
            }
            if (pos.y > H || pos.y < 0 || pos.x < 0 || pos.x > W) { if (!pointerDown) aim = null; }
        }

        // ---------------- touch: aim like a trackpad ----------------
        // The finger can be anywhere (usually low, near the thumb), and the target moves with it, so the finger never covers
        // what you are aiming at. The target starts where you last aimed. Let go to fire; slide down into the strip at the
        // bottom edge (or just tap) to cancel.
        const float AimGain = 1.35f, CancelStrip = 96;
        public static Touch? TestTouch;   // editor tests feed a simulated finger here
        bool touchAiming, cancelArmed; int aimFinger = -1; Vector2 touchStart, touchLast; float touchTime, touchMoved; Vector2? lastAim;
        void TouchInput()
        {
            Touch? cur = null;
            var all = new List<Touch>(); for (int i = 0; i < Input.touchCount; i++) all.Add(Input.GetTouch(i));
            if (TestTouch.HasValue) all.Add(TestTouch.Value);
            foreach (var tc in all) if (!touchAiming ? tc.phase == TouchPhase.Began : tc.fingerId == aimFinger) { cur = tc; break; }
            if (!cur.HasValue)
            {
                if (touchAiming) { touchAiming = false; aimFinger = -1; aim = null; ui.AimCancel(false, false); }   // finger lost: no shot
                return;
            }
            var t0 = cur.Value; var pos = new Vector2(t0.position.x - ViewX, H - t0.position.y);
            if (!touchAiming)
            {
                if (EventSystem.current && EventSystem.current.IsPointerOverGameObject(t0.fingerId)) return;   // buttons
                if (pos.y < 70 * S) return;
                touchAiming = true; aimFinger = t0.fingerId; touchStart = touchLast = pos; touchTime = 0; touchMoved = 0; ui.AudioUnlock();
                cancelArmed = pos.y <= H - CancelStrip * S;      // a touch that starts in the strip arms it once it leaves
                aim = ClampAim(lastAim ?? DefaultAim());
            }
            else
            {
                var d = pos - touchLast; touchLast = pos; touchTime += Time.unscaledDeltaTime; touchMoved += d.magnitude;
                if (aim.HasValue && pos.y <= H - CancelStrip * S) aim = ClampAim(aim.Value + d * AimGain);   // the target holds still while the finger is in the cancel strip
                if (pos.y <= H - CancelStrip * S) cancelArmed = true;
            }
            bool inCancel = cancelArmed && pos.y > H - CancelStrip * S;
            ui.AimCancel(true, inCancel);
            if (t0.phase == TouchPhase.Ended || t0.phase == TouchPhase.Canceled)
            {
                bool tap = touchTime < 0.22f && touchMoved < 12 * S;
                touchAiming = false; aimFinger = -1; ui.AimCancel(false, false);
                if (!inCancel && !tap && t0.phase == TouchPhase.Ended && balls > 0 && ball == null && aim.HasValue) { lastAim = aim; Fire(aim.Value.x, aim.Value.y); }
                aim = null;
            }
        }
        Vector2 ClampAim(Vector2 a) => new Vector2(Mathf.Clamp(a.x, 14 * S, W - 14 * S), Mathf.Clamp(a.y, 150 * S, pivotY - 50 * S));
        Vector2 DefaultAim()
        {
            // the middle of what is standing, a natural first target
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue; int n = 0;
            foreach (var it in board.items) { if (!it.alive || it.off || it.rb == null) continue; var p = P(it.rb.position); x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); n++; }
            return n > 0 ? new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f) : new Vector2(W * 0.5f, H * 0.42f);
        }

        Vector2 Muzzle() { float sn = Mathf.Sin(cannonAng); return new Vector2(cx + sn * 95 * S, pivotY + Mathf.Abs(sn) * 8 * S + recoil * 16 * S); }
        Vector2 Pivot() => new Vector2(cx, H + 60 * S);

        void Fire(float tx, float ty)
        {
            undo.Push((board.Snapshot(), balls, shotsFired));
            balls--; shotsFired++; ui.Refresh(lvIndex, board.MonstersLeft, balls, LV.balls);
            var m = Muzzle();
            ball = new Ball { arc = Mathf.Min(110 * S, Vector2.Distance(new Vector2(tx, ty), m) * 0.3f), dur = 0.36f, x0 = m.x, y0 = m.y, x1 = tx, y1 = ty, x = m.x, y = m.y };
            recoil = 1; shake = Mathf.Max(shake, 4);
            Puffs(m.x, m.y - 10 * S, 5, new Color(1, 1, 1, 0.9f), 13 * S);
            for (int i = 0; i < 6; i++) { float a = -Mathf.PI / 2 + (Random.value - 0.5f) * 1.6f, sp = (160 + Random.value * 200) * S; Add(new Particle { sr = GetSR(), k = Spark, x = m.x, y = m.y, vx = Mathf.Cos(a) * sp, vy = Mathf.Sin(a) * sp, life = 0.25f, max = 0.25f, c = Art.C("#ffe27a"), size = 4 * S }); }
            Puffs(m.x, m.y, 6, Color.white, 10 * S);
            sfx.Play("fire"); ui.Coach(""); MonsBrace(); TutorialFired();
        }

        void LandBall()
        {
            var r = board.Shoot(Wd(ball.x1, ball.y1));
            sinceShot = 0; offThisShot = 0;
            if (r.kind == ShotKind.Miss) { ball.miss = true; ball.t = 0; ball.dur = 0.3f; sfx.Play("whoosh"); laughT = 1.3f; sfx.Later("laugh", 0.25f); return; }
            hitstop = 0.05f;
            views.TryGetValue(r.it.id, out var v);
            if (r.kind == ShotKind.Bounce || r.kind == ShotKind.Clang)
            {
                // monsters and the duck can't be hurt, steel can't break: the ball boings off (and the monsters laugh)
                sfx.Play(r.kind == ShotKind.Clang ? "clang" : "bonk"); StarsBurst(ball.x1, ball.y1);
                if (v != null) { v.punch = 1; v.flash = 0.7f; }
                if (Cfg.Living(r.it.t)) MonBonk(r.it, Wd(ball.x0, ball.y0).x);
                if (r.kind == ShotKind.Bounce) { laughT = 1.3f; sfx.Later("laugh", 0.2f); if (Cfg.Living(r.it.t)) TutorialBounce(); }
                ball.bounce = true; ball.miss = true; ball.t = 0; ball.dur = 0.55f; ball.vx = (ball.x1 < cx ? -1 : 1) * 160 * S; ball.vy = -260 * S; ball.x = ball.x1; ball.y = ball.y1;
                return;
            }
            if (r.kind == ShotKind.Crack)
            {
                if (v != null) { v.punch = 1; v.flash = 1; StyleView(r.it, v); }
                Nudge(r.it.rb.position, 2f, 0.5f);
                Add(new Particle { sr = GetSR(), k = RingP, x = ball.x1, y = ball.y1, size = 6 * S, life = 0.25f, max = 0.25f });
                sfx.Play(r.it.t == 'S' ? "thud" : "crack");
                Chips(ball.x1, ball.y1, cell, Art.Chips(r.it.t), 5); shake = Mathf.Max(shake, 3);
            }
            else { shake = Mathf.Max(shake, 7); zoomPunch = Mathf.Max(zoomPunch, 0.35f); }
            ball = null;
        }

        public void DoUndo()
        {
            if (undo.Count == 0 || ball != null) return;
            var u = undo.Pop();
            board = Hook(Board.Restore(board, u.snap, transform));
            BuildViews(false); BuildMons(false); cheer = false;
            balls = u.balls; shotsFired = u.shots; ended = false; lostOut = false; sinceShot = 9; offThisShot = 0; ClearParticles();
            ui.HideEnd(); ui.Refresh(lvIndex, board.MonstersLeft, balls, LV.balls);
        }
        public void Restart() => LoadLevel(lvIndex);
        public void Next() => ui.Loading(0.9f, () => LoadLevel(lvIndex + 1));
        // test hooks: used by the editor tools and by the ?stress test mode in builds
        public bool DebugFire(int item) { var it = board.items[item]; if (!it.alive || it.off || it.rb == null) return false; var p = P(it.rb.position); debugAim = null; Fire(p.x, p.y); return true; }
        Vector2? debugAim;
        // aim like a player: the aim line sweeps from where it was to the target (k = 0..1)
        public void DebugAim(int item, Vector2 from, float k) { var it = board.items[item]; if (it.rb == null) return; var p = P(it.rb.position); debugAim = Vector2.Lerp(from, p, Mathf.SmoothStep(0, 1, k)); }
        public Vector2 DebugAimStart => new Vector2(cx + 60 * S, pivotY - 260 * S);
        public bool DebugEnded => ended;
        public int QaBalls => balls;
        // a random standing block, TNT half the time when there is one (for the ?stress test mode)
        public int QaTarget(System.Random r)
        {
            var all = new List<int>(); var tnt = new List<int>();
            for (int i = 0; i < board.items.Count; i++) { var it = board.items[i]; if (!it.alive || it.off || it.rb == null || Cfg.Living(it.t)) continue; all.Add(i); if (it.t == 'T') tnt.Add(i); }
            if (all.Count == 0) return -1;
            return tnt.Count > 0 && r.Next(2) == 0 ? tnt[r.Next(tnt.Count)] : all[r.Next(all.Count)];
        }
        public bool DebugReady => ball == null && board.Settled;
        public int DebugLeft => board.MonstersLeft;
        public bool CanUndo => undo.Count > 0 && ball == null;

        // ---------------- loop ----------------
        void Update()
        {
            if (board == null) return;
            if (Screen.width != screenW || Screen.height != screenH) Layout();
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            TutorialTick(dt);
            HandleInput();
            Step(dt);
            Draw();
        }

        void Step(float dt)
        {
            t += dt;
            if (hitstop > 0) { hitstop -= dt; return; }
            float scale = slowT > 0 ? 0.4f : 1; slowT = Mathf.Max(0, slowT - dt);
            float d = dt * scale;
            recoil = Mathf.Max(0, recoil - d * 4); shake = Mathf.Max(0, shake - d * 22); zoomPunch = Mathf.Max(0, zoomPunch - d * 2.5f); laughT = Mathf.Max(0, laughT - d); sinceShot += d; sinceOff += d;

            var p = Pivot(); Vector2? tgt = ball != null && !ball.miss ? new Vector2(ball.x1, ball.y1) : aim;
            if (tgt.HasValue) { float want = Mathf.Clamp(Mathf.Atan2(tgt.Value.x - p.x, p.y - tgt.Value.y), -1.05f, 1.05f); cannonAng += (want - cannonAng) * Mathf.Min(1, d * 14); }
            else if (ball == null) cannonAng += (0 - cannonAng) * Mathf.Min(1, d * 3);

            if (ball != null)
            {
                ball.t += d / ball.dur; float k = Mathf.Min(1, ball.t);
                if (!ball.miss)
                {
                    float arc = Mathf.Sin(k * Mathf.PI) * ball.arc;
                    ball.x = ball.x0 + (ball.x1 - ball.x0) * k; ball.y = ball.y0 + (ball.y1 - ball.y0) * k - arc; ball.r = 1.7f - 1.15f * k;
                    if (k >= 1) LandBall();
                }
                else
                {
                    if (ball.bounce) { ball.vy += 900 * S * d; ball.x += ball.vx * d; ball.y += ball.vy * d; ball.r = 0.55f; }
                    else { ball.r = 0.58f * (1 - k); ball.y = ball.y1 - k * 40 * S; }   // missed: it flies on into the distance
                    if (k >= 1) ball = null;
                }
            }

            int before = 0; foreach (var it in board.items) if (it.t == 'M' && it.off) before++;
            board.Step(d);
            int after = 0; foreach (var it in board.items) if (it.t == 'M' && it.off) after++;
            if (offThisShot >= 3 && slowT == 0 && sinceShot < 1.2f && after > before) slowT = 0.35f;

            foreach (var it in board.items)
            {
                if (!views.TryGetValue(it.id, out var v)) continue;
                v.dizzy = Mathf.Max(0, v.dizzy - d); v.pop = Mathf.Max(0, v.pop - d * 2.2f); v.punch = Mathf.Max(0, v.punch - d * 3.2f); v.flash = Mathf.Max(0, v.flash - d * 6); if (v.intro < 1) v.intro += d / 0.38f;
            }
            StepParticles(d);
            CheckEnd();
        }

        void CheckEnd()
        {
            if (ended && lostOut && board.MonstersLeft == 0 && !board.DuckLost) { ended = false; lostOut = false; cheer = false; }   // a late faller turns the loss into a win
            if (ended || ball != null || sinceShot < 0.3f) return;
            int left = board.MonstersLeft;
            // the remaining monsters are calm: none of them moving, no block near them flying about
            bool calm = true;
            foreach (var it in board.items)
            {
                if (!it.alive || it.off) continue;
                float v = it.rb.linearVelocity.magnitude, w = Mathf.Abs(it.rb.angularVelocity);
                if (it.t == 'M' ? v > 0.6f || w > 90 : v > 1.5f) { calm = false; break; }   // a gentle wobble in place is calm
            }
            calmT = calm ? calmT + Time.deltaTime : 0;
            // a win shows a beat after the last monster drops (blocks may still be rocking: that doesn't matter);
            // the out-of-balls loss waits until the remaining monsters are clearly staying put, at most 4 s
            bool ready = left == 0 ? sinceOff > 0.5f : board.Settled || calmT > 0.35f || sinceShot > 2.5f;
            if (!ready) return;
            if (offThisShot >= 2)
            {
                int n = offThisShot;
                ui.Banner(n >= 4 ? "Monster avalanche!" : n == 3 ? "Triple topple!" : "Double topple!", n >= 4 ? Art.C("#ff6b57") : n == 3 ? Art.C("#b065ff") : Art.C("#22b8a6"));
                sfx.Play("combo" + Mathf.Min(5, n)); offThisShot = 0;
            }
            if (board.DuckLost) { End(false, "The duck fell!", "Ducks must stay on the island. Undo and try again.", 0); return; }
            if (left == 0)
            {
                int used = shotsFired, stars = used <= LV.par ? 3 : used == LV.par + 1 ? 2 : 1;
                if (stars > StarsOf(lvIndex)) PlayerPrefs.SetInt("mt_s" + lvIndex, stars);
                TutorialWon();
                PlayerPrefs.Save();
                End(true, stars == 3 ? "Perfect topple!" : "Toppled!", used + (used == 1 ? " ball" : " balls") + " used. Best: " + LV.par + ".", stars);
                return;
            }
            if (balls == 0 && shotsFired > 0) { lostOut = true; End(false, "Out of balls", left + (left == 1 ? " monster is" : " monsters are") + " still on the island.", 0); }
        }
        bool lostOut;

        System.Collections.IEnumerator Later(float s, System.Action a) { yield return new WaitForSecondsRealtime(s); a(); }

        void End(bool win, string title, string text, int stars)
        {
            ended = true; aim = null;
            if (win && lvIndex == LevelCount - 1)
            {
                // the last level: the big congratulations screen instead of the usual card
                int total = 0; for (int i = 0; i < LevelCount; i++) total += Mathf.Max(StarsOf(i), i == lvIndex ? stars : 0);
                StartCoroutine(Later(1.1f, () => ui.ShowFinale(LevelCount, total)));
            }
            else ui.ShowEnd(win, title, text, stars, lvIndex + 1 < LevelCount);
            if (win) { sfx.Later("win", 0.35f); Confetti(); } else { sfx.Later("lose", 0.3f); cheer = true; }
        }

        // ---------------- drawing ----------------
        void Draw()
        {
            // smooth noise shake (not per-frame jitter) and a small zoom punch on big hits
            float tr = Mathf.Min(1, shake / 16f), amp = tr * tr * 18 * S / cell;
            var shakeOff = new Vector2(Mathf.PerlinNoise(t * 22, 1.3f) - 0.5f, Mathf.PerlinNoise(4.7f, t * 22) - 0.5f) * 2 * amp;
            cam.transform.rotation = Quaternion.Euler(0, 0, (Mathf.PerlinNoise(t * 18, 9.1f) - 0.5f) * 2 * tr * tr * 1.6f);
            cam.orthographicSize = H / (2 * cell) * (1 - 0.035f * zoomPunch * zoomPunch);
            cam.transform.position = new Vector3(board.cols / 2f + (W / 2 - cx) / cell + shakeOff.x, (groundY - H / 2) / cell + shakeOff.y, -10);

            foreach (var it in board.items)
            {
                if (!it.alive || !views.TryGetValue(it.id, out var v) || !v.tr) continue;
                float pop = 1 - v.pop * v.pop, punch = 1 + v.punch * 0.08f;
                // draw order by height in 0.1-cell rows, 20 slots a row: blocks take slot 0, monsters slots 10+ (see Monsters.cs)
                int order = it.off ? -80 : RowOrder(it.rb.position.y);
                v.sr.sortingOrder = order;
                // blocks simply fade in, one after another: no bouncing or growing
                float ik = Mathf.Clamp01(v.intro), grow = 1;
                v.sr.enabled = v.intro > 0; v.sr.color = new Color(1, 1, 1, ik);
                {
                    // springy squash when hit or jolted, anchored at the block's base
                    float wob = 0;   // solid blocks don't wobble: hits show as a flash
                    var sc = new Vector3(v.baseScale.x * (1 + wob), v.baseScale.y * (1 - wob), 1) * grow;
                    v.tr.localScale = sc;
                    v.tr.localPosition = v.basePos + new Vector3(0, -(1 - grow) * 0.3f - wob * it.h * 0.5f, 0);
                }
                if (flashMat) { v.sr.GetPropertyBlock(mpb); mpb.SetFloat("_Flash", v.flash); v.sr.SetPropertyBlock(mpb); }
            }

            // cannon seen from behind: it turns on its back knob so the barrel's mouth points where you aim
            var cs = cannon.sprite;
            if (cs)
            {
                var m = Muzzle();
                float w = Mathf.Min(W * 0.58f, cannonWidth * S), h = w * cs.rect.height / cs.rect.width, len = 0.5f * h;
                float kx = cx, ky = pivotY + len + recoil * 16 * S, a = Mathf.Atan2(m.x - kx, ky - m.y);
                Place(cannon, new Vector2(kx, ky), w, h);
                if (cannonShadow.sprite) Place(cannonShadow, new Vector2(cx, pivotY + len + 0.44f * h), w * 1.12f, h * 0.2f);
                cannon.transform.rotation = Quaternion.Euler(0, 0, -a * Mathf.Rad2Deg);
                // kick: the barrel squashes on firing and springs back
                float kick = 0;   // the cannon recoils back, it doesn't squash
                var cl = cannon.transform.localScale; cannon.transform.localScale = new Vector3(cl.x * (1 + kick), cl.y * (1 - kick * 0.8f), 1);
                if (flashMat) { cannon.GetPropertyBlock(mpb); mpb.SetFloat("_Flash", recoil * recoil * 0.6f); cannon.SetPropertyBlock(mpb); }
            }

            // aim: the same everywhere, it never tells you whether a shot is good
            bool showAim = aim.HasValue && !ended;
            reticle.enabled = showAim;
            for (int i = 0; i < dots.Count; i++) dots[i].enabled = showAim;
            if (showAim)
            {
                var m = Muzzle(); var a = aim.Value; float arcH = Mathf.Min(110 * S, Vector2.Distance(a, m) * 0.3f);
                for (int i = 0; i < dots.Count; i++)
                {
                    float k = (i + 1 - Mathf.Repeat(t * 2.2f, 1)) / 14f, arc = Mathf.Sin(k * Mathf.PI) * arcH;
                    float r = (5 - k * 2.4f) * S * 2;
                    Place(dots[i], new Vector2(m.x + (a.x - m.x) * k, m.y + (a.y - m.y) * k - arc), r, r);
                    dots[i].color = new Color(1, 1, 1, 0.95f - k * 0.4f);
                }
                float pulse = 1 + Mathf.Sin(t * 7) * 0.05f;
                Place(reticle, a, 56 * S * pulse, 56 * S * pulse);
                reticle.transform.rotation = Quaternion.Euler(0, 0, t * 25);
            }
            ballR.enabled = ball != null;
            if (ball != null)
            {
                float R = 17 * S * ball.r * 2; Place(ballR, new Vector2(ball.x, ball.y), R, R);
                ballR.transform.rotation = Quaternion.Euler(0, 0, -t * 720);
                trailT -= Time.unscaledDeltaTime;
                if (trailT <= 0 && !ball.miss) { trailT = 0.016f; Add(new Particle { sr = GetSR(), k = Trail, x = ball.x, y = ball.y, size = R * 0.42f, life = 0.22f, max = 0.22f }); }
            }
            TickMons(Time.unscaledDeltaTime * (slowT > 0 ? 0.4f : 1), cheer);
            DrawParticles();
        }


        // ---------------- particles (pixels, like the prototype) ----------------
        SpriteRenderer GetSR() { var sr = pool.Count > 0 ? pool.Pop() : NewSR("fx", 24000); sr.enabled = true; return sr; }
        void Add(Particle q) => parts.Add(q);
        void Chips(float x, float y, float w, Color[] cols, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float a = -Mathf.PI / 2 + (Random.value - 0.5f) * 2.6f, s = (180 + Random.value * 320) * S;
                Add(new Particle { sr = GetSR(), k = Chip, x = x + (Random.value - 0.5f) * w * 0.6f, y = y, vx = Mathf.Cos(a) * s, vy = Mathf.Sin(a) * s, rot = Random.value * 6, vr = (Random.value - 0.5f) * 16, life = 1.2f, max = 1.2f, c = cols[i % cols.Length], w = (6 + Random.value * 9) * S, h = (4 + Random.value * 6) * S });
            }
        }
        void Puffs(float x, float y, int n, Color c, float size)
        {
            for (int i = 0; i < n; i++) { float a = Random.value * 6.28f, s = (30 + Random.value * 90) * S; Add(new Particle { sr = GetSR(), k = Puff, x = x, y = y, vx = Mathf.Cos(a) * s, vy = Mathf.Sin(a) * s - 20 * S, life = 0.6f, max = 0.6f, c = c, size = size * (0.6f + Random.value * 0.6f) }); }
        }
        void StarsBurst(float x, float y, int n = 5)
        {
            for (int i = 0; i < n; i++) { float a = -Mathf.PI / 2 + (i - (n - 1) / 2f) * 0.5f + (n == 1 ? (Random.value - 0.5f) * 2 : 0), s = 160 * S; Add(new Particle { sr = GetSR(), k = StarP, x = x, y = y, vx = Mathf.Cos(a) * s, vy = Mathf.Sin(a) * s, life = 0.6f, max = 0.6f, size = 7 * S }); }
        }
        static float BackOut(float x) { const float c = 1.9f; x -= 1; return 1 + (c + 1) * x * x * x + c * x * x; }

        // the block's own picture breaks into pieces that tumble away
        static readonly Dictionary<string, Sprite[]> shardCache = new Dictionary<string, Sprite[]>();
        void Shards(Item it, View v, Vector2 p)
        {
            var sp = v.sr.sprite; if (!sp) return;
            int cols = it.gw > 1 ? 4 : 2, rows = 2;
            string key = sp.name + "#" + cols;   // the same picture breaks into 4 or 8 pieces depending on block width
            if (!shardCache.TryGetValue(key, out var parts) || parts.Length != cols * rows)
            {
                parts = new Sprite[cols * rows]; var rc = sp.rect;
                for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++)
                    parts[j * cols + i] = Sprite.Create(sp.texture, new Rect(rc.x + rc.width * i / cols, rc.y + rc.height * j / rows, rc.width / cols, rc.height / rows), new Vector2(0.5f, 0.5f), sp.pixelsPerUnit);
                shardCache[key] = parts;
            }
            float bw = (it.t == 'B' ? 1.04f : it.w * 1.05f) * cell, bh = (it.t == 'B' ? 1.04f : it.h * 1.13f) * cell, rot = it.rb.rotation * Mathf.Deg2Rad;
            if (it.vert) { bw = it.h * 1.03f * cell; bh = it.w * 1.35f * cell; rot += Mathf.PI / 2; }   // a post: the plank turned upright
            for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++)
            {
                float ox = ((i + 0.5f) / cols - 0.5f) * bw, oy = -((j + 0.5f) / rows - 0.5f) * bh;
                float rx = ox * Mathf.Cos(rot) + oy * Mathf.Sin(rot), ry = -ox * Mathf.Sin(rot) + oy * Mathf.Cos(rot);
                float dirX = ox / (bw * 0.5f), sp2 = (220 + Random.value * 220) * S;
                Add(new Particle { sr = GetSR(), sp = parts[j * cols + i], k = Shard, x = p.x + rx, y = p.y + ry, vx = dirX * sp2 + (Random.value - 0.5f) * 120 * S, vy = -(260 + Random.value * 260) * S + (j == 0 ? -80 * S : 60 * S), rot = -rot, vr = (Random.value - 0.5f) * 14, life = 0.9f, max = 0.9f, w = bw / cols, h = bh / rows });
            }
        }

        void Boom(float x, float y)
        {
            sfx.Play("boom"); shake = Mathf.Max(shake, 16); zoomPunch = 1; Nudge(Wd(x, y), 3.5f, 1f);
            Add(new Particle { sr = GetSR(), k = RingP, x = x, y = y, size = 10, life = 0.45f, max = 0.45f });
            for (int i = 0; i < 14; i++) { float a = Random.value * 6.28f, s = (200 + Random.value * 400) * S; Add(new Particle { sr = GetSR(), k = Spark, x = x, y = y, vx = Mathf.Cos(a) * s, vy = Mathf.Sin(a) * s, life = 0.5f, max = 0.5f, c = i % 2 == 1 ? Art.C("#ffd35c") : Art.C("#ff7a3c"), size = 5 * S }); }
            Puffs(x, y, 8, Art.C("#fff6e0"), 26 * S);
        }
        void Confetti()
        {
            Color[] cols = { Art.C("#ffc93c"), Art.C("#ff7a6b"), Art.C("#22b8a6"), Art.C("#b38cff"), Art.C("#6fd0ff") };
            for (int i = 0; i < 70; i++) Add(new Particle { sr = GetSR(), k = Chip, x = cx + (Random.value - 0.5f) * GW, y = -20 - Random.value * 200, vx = (Random.value - 0.5f) * 120 * S, vy = (80 + Random.value * 200) * S, rot = Random.value * 6, vr = (Random.value - 0.5f) * 10, life = 3, max = 3, c = cols[i % 5], w = 10 * S, h = 6 * S, light = true });
        }
        void StepParticles(float d)
        {
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var q = parts[i]; q.life -= d;
                if (q.k == Chip) { q.vy += (q.light ? 60 : 1500) * S * d; q.x += q.vx * d; q.y += q.vy * d; q.rot += q.vr * d; }
                else if (q.k == Spark || q.k == StarP) { q.vx *= 0.92f; q.vy *= 0.92f; q.x += q.vx * d; q.y += q.vy * d; }
                else if (q.k == Puff) { q.x += q.vx * d; q.y += q.vy * d; q.vx *= 0.94f; q.vy *= 0.94f; }
                else if (q.k == RingP) q.size += 900 * S * d;
                else if (q.k == Shard) { q.vy += 1700 * S * d; q.x += q.vx * d; q.y += q.vy * d; q.rot += q.vr * d; }
                if (q.life <= 0) { q.sr.enabled = false; pool.Push(q.sr); parts.RemoveAt(i); }
            }
        }
        void DrawParticles()
        {
            foreach (var q in parts)
            {
                float a = Mathf.Max(0, q.life / q.max); var sr = q.sr;
                switch (q.k)
                {
                    case Chip: sr.sprite = Art.Square; sr.color = new Color(q.c.r, q.c.g, q.c.b, Mathf.Min(1, a * 2)); Place(sr, new Vector2(q.x, q.y), q.w, q.h); sr.transform.rotation = Quaternion.Euler(0, 0, -q.rot * Mathf.Rad2Deg); break;
                    case Puff: sr.sprite = Art.Circle; sr.color = new Color(q.c.r, q.c.g, q.c.b, a * 0.8f); { float r = q.size * (1.6f - a * 0.6f) * 2; Place(sr, new Vector2(q.x, q.y), r, r); } break;
                    case Spark: sr.sprite = Art.Circle; sr.color = new Color(q.c.r, q.c.g, q.c.b, a); { float r = (q.size * a + 1) * 2; Place(sr, new Vector2(q.x, q.y), r, r); } break;
                    case StarP: sr.sprite = Art.Get("fx", "star"); sr.color = new Color(1, 1, 1, a); { float r = q.size * 2.4f; Place(sr, new Vector2(q.x, q.y), r, r); } break;
                    case Shard: sr.sprite = q.sp; sr.color = new Color(1, 1, 1, Mathf.Min(1, a * 3)); if (q.sp) { Place(sr, new Vector2(q.x, q.y), q.w, q.h); sr.transform.rotation = Quaternion.Euler(0, 0, -q.rot * Mathf.Rad2Deg); } break;
                    case Trail: sr.sprite = Art.Circle; sr.color = new Color(1, 1, 1, a * 0.55f); { float r = q.size * (0.4f + a * 0.6f); Place(sr, new Vector2(q.x, q.y), r, r); } break;
                    case RingP: sr.sprite = Art.Ring; sr.color = new Color(1, 0.95f, 0.77f, a); { float r = q.size * 2; Place(sr, new Vector2(q.x, q.y), r, r); } break;
                }
            }
        }
        void ClearParticles() { foreach (var q in parts) { q.sr.enabled = false; pool.Push(q.sr); } parts.Clear(); }
    }
}
