using System;
using System.Collections.Generic;
using UnityEngine;

namespace MonsterTower
{
    [Serializable] public class LevelDef { public string codes; public int par; public int balls; public string world; public string tip; public string solution; }
    [Serializable] public class LevelList { public LevelDef[] levels; }

    public static class Levels
    {
        static LevelDef[] all;
        public static LevelDef[] All { get { if (all == null) all = JsonUtility.FromJson<LevelList>(Resources.Load<TextAsset>("levels").text).levels; return all; } }
    }

    // Every picture the game draws: the exact files made in the local ComfyUI (monster-tower-art), cut and sized for the game.
    public static class Art
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        public static Sprite Get(string folder, string name)
        {
            string key = folder + "/" + name;
            if (!cache.TryGetValue(key, out var s)) { s = Resources.Load<Sprite>("Art/" + key); cache[key] = s; }
            return s;
        }
        static readonly string[] AllMonsters = { "orange", "blue", "green", "purple", "pink", "yellow", "red", "teal", "mint", "brown", "white", "lilac" };
        static string[] monsters;
        // only monsters whose art is in the build, so a missing render never leaves an invisible monster
        public static string[] Monsters { get { if (monsters == null) { var l = new List<string>(); foreach (var m in AllMonsters) if (Get("monsters", "mon_" + m)) l.Add(m); monsters = l.Count > 0 ? l.ToArray() : new[] { "orange" }; } return monsters; } }
        public static Sprite Monster(string kind, string state)
        {
            var s = Get("monsters", "mon_" + kind + (state.Length > 0 ? "_" + state : ""));
            return s ? s : Get("monsters", "mon_" + kind);
        }
        public static Sprite Block(Item it)
        {
            string n = it.t switch
            {
                'W' => it.gw > 1 ? "plank" : "wood",
                'S' => it.hits >= 2 ? "stone_crack2" : it.hits == 1 ? "stone_crack1" : "stone",
                'I' => it.hits > 0 ? "ice_crack" : "ice",
                'T' => "tnt", 'X' => "steel", 'J' => "jelly", 'B' => "barrel", _ => "wood"
            };
            var s = Get("blocks", n);
            if (!s && n.Contains("crack")) s = Get("blocks", n.StartsWith("stone") ? "stone" : "ice");
            return s;
        }
        public static Color[] Chips(char t) => t switch
        {
            'W' => new[] { C("#f0a85a"), C("#c97a35"), C("#ffd29a") },
            'S' => new[] { C("#7f8aa0"), C("#5d6678") },
            'I' => new[] { C("#e8fbff"), C("#9fe3ff"), Color.white },
            'T' => new[] { C("#ff6b57"), C("#2b2440"), C("#ffd35c") },
            'J' => new[] { C("#ff7ab8"), C("#ffb3d6") },
            'B' => new[] { C("#f0a85a"), C("#5d4037") },
            'X' => new[] { C("#9fb1c8"), C("#6c7d94") },
            _ => new[] { Color.white }
        };
        public static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        // ---- shapes drawn in code (no download cost) ----
        static Sprite circle, ring, square, round, reticle, shadow, arrow;
        public static Sprite Circle => circle ? circle : circle = MakeCircle(64, false);
        public static Sprite Square => square ? square : square = Sprite.Create(Tex(4, 4, (x, y) => Color.white), new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
        public static Sprite Ring => ring ? ring : ring = MakeCircle(128, true);
        public static Sprite Shadow => shadow ? shadow : shadow = Sprite.Create(Tex(128, 64, (x, y) => { float dx = (x - 63.5f) / 64f, dy = (y - 31.5f) / 32f; float d = Mathf.Sqrt(dx * dx + dy * dy); return new Color(1, 1, 1, Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d)); }), new Rect(0, 0, 128, 64), new Vector2(0.5f, 0.5f), 128);
        // white rounded rectangle for UI pills, cards and buttons (9-sliced)
        public static Sprite Round => round ? round : round = MakeRound();
        public static Sprite Reticle => reticle ? reticle : reticle = MakeReticle();
        public static Sprite Restart => arrow ? arrow : arrow = MakeRestart();

        static Texture2D Tex(int w, int h, Func<int, int, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            t.SetPixels(px); t.Apply(false, true); return t;
        }
        static Sprite MakeCircle(int n, bool hollow)
        {
            float r = n / 2f;
            var t = Tex(n, n, (x, y) =>
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                float a = Mathf.Clamp01(r - d);
                if (hollow) a *= Mathf.Clamp01(d - (r - n * 0.12f));
                return new Color(1, 1, 1, a);
            });
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
        static Sprite MakeRound()
        {
            const int n = 64; const float rad = 30f;
            var t = Tex(n, n, (x, y) =>
            {
                float px = Mathf.Clamp(x + 0.5f, rad, n - rad), py = Mathf.Clamp(y + 0.5f, rad, n - rad);
                float d = Mathf.Sqrt((x + 0.5f - px) * (x + 0.5f - px) + (y + 0.5f - py) * (y + 0.5f - py));
                return new Color(1, 1, 1, Mathf.Clamp01(rad - d + 0.5f));
            });
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
        }
        static Sprite MakeReticle()
        {
            const int n = 128; float r = 46f;
            var red = C("#ff5d4d");
            var t = Tex(n, n, (x, y) =>
            {
                float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f, d = Mathf.Sqrt(dx * dx + dy * dy);
                float ringOut = Mathf.Clamp01(1 - Mathf.Abs(d - r) / 6f), ringIn = Mathf.Clamp01(1 - Mathf.Abs(d - r) / 3f);
                float dot = Mathf.Clamp01(9 - d);
                bool tick = (Mathf.Abs(dx) < 3.5f && Mathf.Abs(Mathf.Abs(dy) - (r + 6)) < 10) || (Mathf.Abs(dy) < 3.5f && Mathf.Abs(Mathf.Abs(dx) - (r + 6)) < 10);
                if (ringIn > 0 || dot > 0 || tick) return new Color(red.r, red.g, red.b, Mathf.Max(ringIn, dot, tick ? 1 : 0));
                return new Color(1, 1, 1, ringOut);
            });
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
        static Sprite MakeRestart()
        {
            const int n = 64; float r = 20f, th = 5.5f; var ink = C("#2b2440");
            var t = Tex(n, n, (x, y) =>
            {
                float dx = x + 0.5f - 32, dy = y + 0.5f - 32, d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg; // 0 = right, 90 = up
                float a = 0;
                if (Mathf.Abs(d - r) < th / 2 + 0.5f && !(ang > 20 && ang < 70)) a = Mathf.Clamp01(th / 2 + 0.5f - Mathf.Abs(d - r));
                // arrow head at the gap, pointing up-right
                Vector2 tip = new Vector2(32 + r * 0.95f, 32 + r * 0.55f + 9);
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                if (InTri(p, tip, tip + new Vector2(-13, -3), tip + new Vector2(2, -14))) a = 1;
                return new Color(ink.r, ink.g, ink.b, a);
            });
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float s1 = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x), s2 = (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x), s3 = (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x);
            return (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
        }
    }

    // Sounds are synthesised at start-up (no audio files, no download cost), matching the prototype.
    public class Sfx : MonoBehaviour
    {
        const int Rate = 22050;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource[] voices; int next;
        static System.Random rng = new System.Random(7);

        void Awake()
        {
            voices = new AudioSource[8];
            for (int i = 0; i < voices.Length; i++) { voices[i] = gameObject.AddComponent<AudioSource>(); voices[i].playOnAwake = false; }
            Make("fire", 0.3f, b => { Noise(b, 0, 0.18f, 0.35f, 900); Tone(b, 0, 160, 60, 0.18f, 1, 0.3f); });
            Make("wood", 0.2f, b => { Noise(b, 0, 0.12f, 0.5f, 2600); Tone(b, 0, 320, 140, 0.1f, 2, 0.06f); });
            Make("crack", 0.15f, b => { Tone(b, 0, 2200, 1800, 0.08f, 1, 0.12f); Tone(b, 0.03f, 3100, 2600, 0.06f, 0, 0.08f); });
            Make("ice", 0.3f, b => { for (int i = 0; i < 4; i++) Tone(b, i * 0.03f, 2400 + i * 400, 1800, 0.12f, 0, 0.07f); });
            Make("boom", 0.7f, b => { Noise(b, 0, 0.6f, 0.7f, 500); Tone(b, 0, 120, 40, 0.5f, 0, 0.45f); });
            Make("bonk", 0.2f, b => Tone(b, 0, 420, 180, 0.14f, 1, 0.18f));
            Make("thud", 0.2f, b => Tone(b, 0, 110, 50, 0.16f, 0, 0.3f));
            Make("clang", 0.35f, b => { Tone(b, 0, 1400, 1300, 0.3f, 0, 0.12f); Tone(b, 0, 2100, 1950, 0.25f, 0, 0.07f); });
            Make("boing", 0.3f, b => Tone(b, 0, 300, 700, 0.25f, 0, 0.18f));
            Make("whoosh", 0.32f, b => Noise(b, 0, 0.3f, 0.15f, 1800));
            Make("laugh", 0.35f, b => { for (int i = 0; i < 3; i++) Tone(b, i * 0.11f, 700, 520, 0.08f, 1, 0.08f); });
            Make("quack", 0.25f, b => { Tone(b, 0, 500, 380, 0.09f, 3, 0.08f); Tone(b, 0.12f, 480, 360, 0.09f, 3, 0.08f); });
            Make("win", 0.6f, b => { float[] f = { 523, 659, 784, 1046 }; for (int i = 0; i < 4; i++) Tone(b, i * 0.09f, f[i], f[i], 0.22f, 1, 0.18f); });
            Make("lose", 0.7f, b => { float[] f = { 440, 392, 330 }; for (int i = 0; i < 3; i++) Tone(b, i * 0.14f, f[i], f[i] * 0.97f, 0.25f, 1, 0.15f); });
            for (int k = 0; k < 5; k++) { int kk = k; Make("squeal" + k, 0.3f, b => { float f = 700 + kk * 70; Tone(b, 0, f, f * 1.8f, 0.25f, 0, 0.12f); }); }
            for (int n = 2; n <= 5; n++) { int nn = n; Make("combo" + n, 0.5f, b => { for (int i = 0; i < nn; i++) Tone(b, i * 0.06f, 660 + i * 120, 700 + i * 120, 0.12f, 1, 0.14f); }); }
        }

        void Make(string name, float len, Action<float[]> fill)
        {
            var buf = new float[Mathf.CeilToInt(len * Rate)];
            fill(buf);
            for (int i = 0; i < buf.Length; i++) buf[i] = Mathf.Clamp(buf[i], -1, 1);
            var c = AudioClip.Create(name, buf.Length, 1, Rate, false); c.SetData(buf, 0); clips[name] = c;
        }
        // wave: 0 sine, 1 triangle, 2 square, 3 saw
        static void Tone(float[] b, float delay, float f0, float f1, float dur, int wave, float vol)
        {
            int s0 = (int)(delay * Rate), n = (int)(dur * Rate); double ph = 0;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float k = i / (float)n, f = f0 * Mathf.Pow(Mathf.Max(30, f1) / f0, k);
                ph += f / Rate; float x = (float)(ph % 1.0);
                float v = wave == 0 ? Mathf.Sin(x * 2 * Mathf.PI) : wave == 1 ? 1 - 4 * Mathf.Abs(x - 0.5f) : wave == 2 ? (x < 0.5f ? 1 : -1) : 2 * x - 1;
                b[s0 + i] += v * vol * Mathf.Pow(0.001f / 1f, k) * 1.4f;
            }
        }
        static void Noise(float[] b, float delay, float dur, float vol, float cutoff)
        {
            int s0 = (int)(delay * Rate), n = (int)(dur * Rate); float y = 0, a = Mathf.Clamp01(2 * Mathf.PI * cutoff / Rate);
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float k = i / (float)n, x = (float)(rng.NextDouble() * 2 - 1) * (1 - k) * (1 - k);
                y += a * (x - y); b[s0 + i] += y * vol * 2f;
            }
        }

        public void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (!clips.TryGetValue(name, out var c)) return;
            var v = voices[next = (next + 1) % voices.Length];
            // a little pitch variety so repeated hits never sound copy-pasted
            v.pitch = pitch * (name.StartsWith("win") || name.StartsWith("lose") || name.StartsWith("combo") ? 1 : UnityEngine.Random.Range(0.93f, 1.07f));
            v.PlayOneShot(c, vol);
        }
        public void Later(string name, float delay) => StartCoroutine(PlayLater(name, delay));
        System.Collections.IEnumerator PlayLater(string n, float d) { yield return new WaitForSeconds(d); Play(n); }
    }
}
