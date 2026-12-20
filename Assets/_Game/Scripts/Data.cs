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
                'W' => it.Long ? "plank" : "wood",
                'S' => it.Long ? (it.hits >= 2 ? "stone_bar_crack2" : it.hits == 1 ? "stone_bar_crack1" : "stone_bar") : it.hits >= 2 ? "stone_crack2" : it.hits == 1 ? "stone_crack1" : "stone",
                'I' => it.Long ? (it.hits > 0 ? "ice_bar_crack" : "ice_bar") : it.hits > 0 ? "ice_crack" : "ice",
                'T' => "tnt", 'X' => it.Long ? "steel_bar" : "steel", 'J' => "jelly", 'B' => "barrel", _ => "wood"
            };
            var s = Get("blocks", n);
            if (!s && n.Contains("_bar")) s = Get("blocks", n.Substring(0, n.IndexOf("_bar") + 4));                 // no cracked bar art: the plain bar
            if (!s && n.Contains("crack")) s = Get("blocks", n.StartsWith("stone") ? "stone" : "ice");
            if (!s && n.EndsWith("_bar")) s = Get("blocks", n.Substring(0, n.Length - 4));                          // no bar art at all: the block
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
        // each shape is saved once as Art/ui/<name>.png (Monster Tower > 3. Add missing scene objects), so the scene can use it
        // and it can be edited or replaced; the code version is only a fallback if the file is missing
        static Sprite Saved(string n) => Get("ui", n);
        public static Sprite Circle => circle ? circle : circle = Saved("circle") ?? MakeCircle(64, false);
        public static Sprite Square => square ? square : square = Saved("square") ?? MakeSquare();
        public static Sprite Ring => ring ? ring : ring = Saved("ring") ?? MakeCircle(128, true);
        public static Sprite Shadow => shadow ? shadow : shadow = Saved("shadow") ?? MakeShadow();
        // white rounded rectangle for UI pills, cards and buttons (9-sliced)
        public static Sprite Round => round ? round : round = Saved("round") ?? MakeRound();
        public static Sprite Reticle => reticle ? reticle : reticle = Saved("reticle") ?? MakeReticle();
        public static Sprite Restart => arrow ? arrow : arrow = Saved("restart") ?? MakeRestart();
        public static Sprite MakeSquare() => Sprite.Create(Tex(4, 4, (x, y) => Color.white), new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
        public static Sprite MakeShadow() => Sprite.Create(Tex(128, 64, (x, y) => { float dx = (x - 63.5f) / 64f, dy = (y - 31.5f) / 32f; float d = Mathf.Sqrt(dx * dx + dy * dy); return new Color(1, 1, 1, Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d)); }), new Rect(0, 0, 128, 64), new Vector2(0.5f, 0.5f), 128);

        static Texture2D Tex(int w, int h, Func<int, int, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            t.SetPixels(px); t.Apply(false, !Application.isEditor); return t;
        }
        public static Sprite MakeCircle(int n, bool hollow)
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
        public static Sprite MakeRound()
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
        public static Sprite MakeReticle()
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
        public static Sprite MakeRestart()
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


}
