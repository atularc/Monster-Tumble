using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonsterTower
{
    // Rules shared with the web prototype (monster-tower-prototype/phys.js) and the level simulator.
    // Units: 1 world unit = 1 grid cell. Y up. The island's top surface is y = 0.
    public static class Cfg
    {
        public const float Gravity = 30f, FallLine = -0.6f, Ground = -1.9f, KillLine = -9f, IslandMargin = 0.15f, Stumble = 0.16f;
        public const float BlastRadius = 1.75f, BlastSpeed = 10f, BlastLift = 3.5f, BlastShatter = 1.15f;
        public const float Step = 1f / 60f;

        public static float Density(char t) => t switch { 'W' => 1f, 'S' => 2.6f, 'I' => 0.9f, 'T' => 1f, 'M' => 0.55f, 'F' => 0.5f, 'X' => 3f, 'J' => 0.7f, 'B' => 1f, _ => 1f };
        public static float Friction(char t) => t switch { 'W' => 0.65f, 'S' => 0.75f, 'I' => 0.08f, 'T' => 0.6f, 'M' => 0.4f, 'F' => 0.4f, 'X' => 0.7f, 'J' => 0.5f, 'B' => 0.5f, _ => 0.6f };
        public static float Bounce(char t) => t == 'J' ? 0.85f : 0.05f;
        public static int Hp(char t) => t switch { 'W' => 1, 'I' => 2, 'S' => 3, 'J' => 1, 'B' => 1, _ => 0 };   // X (steel) never breaks
        public static bool Living(char t) => t == 'M' || t == 'F';
        public static bool Shatters(char t) => t == 'W' || t == 'I' || t == 'J' || t == 'B';
    }

    public struct ItemDef { public int id; public char t; public int x, y, w; public bool vert; }   // vert: a wooden post w cells tall

    public class Item
    {
        public int id; public char t; public int gw; public float w, h; public bool vert;
        public bool alive = true, off; public int hits;
        public Rigidbody2D rb; public Collider2D col; public GameObject go;
        public float prevVy;
        public Vector2 Pos => rb.position;
        public float Angle => rb.rotation * Mathf.Deg2Rad;
    }

    public enum ShotKind { Miss, Bounce, Clang, Crack, Break, Boom }
    public struct Shot { public ShotKind kind; public Item it; }

    public class Board
    {
        public readonly List<Item> items = new List<Item>();
        public int cols, rows; public float half;
        public float time, still; float acc;
        readonly List<(Item it, float at)> pending = new List<(Item, float)>();
        public GameObject root;
        public readonly string codes;
        // every board lives in its own physics world, so a level always plays out the same way
        Scene scene; PhysicsScene2D phys;
        public static Func<Scene> NewWorld = () => SceneManager.CreateScene("Board" + (++worldN), new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        public static Action<Scene> CloseWorld = s => { if (s.IsValid() && s.isLoaded) SceneManager.UnloadSceneAsync(s); };
        static int worldN;

        public Action<Item, string> OnRemove;
        public Action<Item, Vector2> OnBoom;
        public Action<Item> OnOff, OnStumble;

        static readonly Dictionary<char, PhysicsMaterial2D> mats = new Dictionary<char, PhysicsMaterial2D>();
        static PhysicsMaterial2D Mat(char t)
        {
            if (!mats.TryGetValue(t, out var m) || m == null) { m = new PhysicsMaterial2D("mt_" + t) { friction = Cfg.Friction(t), bounciness = Cfg.Bounce(t) }; mats[t] = m; }
            return m;
        }

        public static List<ItemDef> Parse(string codes)
        {
            var list = new List<ItemDef>();
            var parts = codes.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                var c = parts[i];
                bool post = c[0] == 'P';   // P = an upright wooden post: column, row, height
                list.Add(new ItemDef { id = i, t = post ? 'W' : c[0], x = c[1] - '0', y = c[2] - '0', w = c[3] - '0', vert = post });
            }
            return list;
        }

        public static void SetupPhysics()
        {
            Physics2D.simulationMode = SimulationMode2D.Script;
            Physics2D.gravity = new Vector2(0, -Cfg.Gravity);
            Physics2D.velocityIterations = 10;
            Physics2D.positionIterations = 4;
            Physics2D.queriesStartInColliders = true;
        }

        public Board(string codes, Transform parent = null)
        {
            this.codes = codes;
            SetupPhysics();
            var defs = Parse(codes);
            foreach (var d in defs) { cols = Mathf.Max(cols, d.x + (d.vert ? 1 : d.w)); rows = Mathf.Max(rows, d.y + (d.vert ? d.w : 1)); }
            half = cols / 2f + Cfg.IslandMargin;
            scene = NewWorld();
            phys = scene.GetPhysicsScene2D();
            root = new GameObject("Board");
            SceneManager.MoveGameObjectToScene(root, scene);

            var island = new GameObject("Island") { layer = 0 };
            island.transform.SetParent(root.transform, false);
            island.transform.position = new Vector2(cols / 2f, -0.5f);
            var ib = island.AddComponent<BoxCollider2D>(); ib.size = new Vector2(half * 2, 1f);
            ib.sharedMaterial = new PhysicsMaterial2D("island") { friction = 0.8f, bounciness = 0f };

            var meadow = new GameObject("Meadow");
            meadow.transform.SetParent(root.transform, false);
            meadow.transform.position = new Vector2(cols / 2f, Cfg.Ground - 0.5f);
            var mb = meadow.AddComponent<BoxCollider2D>(); mb.size = new Vector2(120f, 1f);
            mb.sharedMaterial = new PhysicsMaterial2D("meadow") { friction = 0.9f, bounciness = 0f };

            foreach (var d in defs) items.Add(Build(d));
        }

        Item Build(ItemDef d)
        {
            bool living = Cfg.Living(d.t);
            float w = living ? 0.86f : d.vert ? 0.42f : d.w - 0.03f, h = living ? 0.96f : d.vert ? d.w - 0.03f : 0.995f;
            var go = new GameObject(d.t.ToString() + d.id);
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector2(d.x + (d.vert ? 0.5f : d.w / 2f), d.y + h / 2f + (living ? 0f : 0.0025f));
            var rb = go.AddComponent<Rigidbody2D>();
            rb.sleepMode = RigidbodySleepMode2D.StartAsleep;
            rb.useAutoMass = true;
            rb.linearDamping = 0f; rb.angularDamping = 0f;
            rb.interpolation = RigidbodyInterpolation2D.None;
            Collider2D col;
            if (living)
            {
                var pc = go.AddComponent<PolygonCollider2D>();
                float hw = w / 2, hh = h / 2, c = 0.24f;
                pc.points = new[] {
                    new Vector2(-hw + c, -hh), new Vector2(hw - c, -hh), new Vector2(hw, -hh + c), new Vector2(hw, hh - c),
                    new Vector2(hw - c, hh), new Vector2(-hw + c, hh), new Vector2(-hw, hh - c), new Vector2(-hw, -hh + c) };
                col = pc;
            }
            else if (d.t == 'B') { var cc = go.AddComponent<CircleCollider2D>(); cc.radius = 0.48f; col = cc; }
            else { var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(w, h); col = bc; }
            col.density = Cfg.Density(d.t);
            col.sharedMaterial = Mat(d.t);
            return new Item { id = d.id, t = d.t, gw = d.w, w = w, h = h, rb = rb, col = col, go = go, vert = d.vert };
        }

        public void WakeAll() { foreach (var it in items) if (it.alive) it.rb.WakeUp(); still = 0; }

        public void Step(float dt)
        {
            acc += dt;
            int guard = 0;
            while (acc >= Cfg.Step && guard++ < 8) { acc -= Cfg.Step; Tick(); }
            if (guard >= 8) acc = 0;
        }

        public void Tick()
        {
            time += Cfg.Step;
            phys.Simulate(Cfg.Step);
            for (int i = pending.Count - 1; i >= 0; i--) if (time >= pending[i].at) { var p = pending[i].it; pending.RemoveAt(i); Explode(p); }
            foreach (var it in items)
            {
                if (!it.alive) continue;
                // Hard landing: monsters stumble sideways. On a wide flat block they recover; near an edge or on a slope they topple.
                if (Cfg.Living(it.t) && !it.off)
                {
                    var v = it.rb.linearVelocity; float prev = it.prevVy;
                    if (prev < -2.2f && v.y > prev * 0.4f)
                    {
                        var c = it.rb.position; float dir = Mathf.Sign(c.x - cols / 2f); if (Mathf.Abs(c.x - cols / 2f) < 1e-4f) dir = it.id % 2 == 1 ? 1 : -1;
                        it.rb.AddForceAtPosition(new Vector2(dir * Cfg.Stumble * -prev * it.rb.mass, 0), c, ForceMode2D.Impulse);
                        OnStumble?.Invoke(it);
                    }
                    it.prevVy = v.y;
                }
                float y = it.rb.position.y;
                if (!it.off && y < Cfg.FallLine) { it.off = true; OnOff?.Invoke(it); }
                if (y < Cfg.KillLine) Remove(it, "gone");
            }
            bool moving = pending.Count > 0;
            if (!moving)
                foreach (var it in items)
                {
                    if (!it.alive || !it.rb.IsAwake() || it.rb.position.y <= Cfg.KillLine + 1) continue;
                    if (it.rb.linearVelocity.sqrMagnitude > 0.004f || Mathf.Abs(it.rb.angularVelocity) > 0.05f * Mathf.Rad2Deg) { moving = true; break; }
                }
            still = moving ? 0 : still + Cfg.Step;
        }

        public bool Settled => still > 0.35f;

        void Remove(Item it, string why)
        {
            if (!it.alive) return;
            it.alive = false;
            Kill(it.go);
            OnRemove?.Invoke(it, why);
        }

        public Item ItemAt(Vector2 p)
        {
            foreach (var it in items) if (it.alive && it.go.activeSelf && it.col.OverlapPoint(p)) return it;
            return null;
        }

        // A ball lands at world point p. Only blocks take damage; it bounces off monsters and the duck.
        public Shot Shoot(Vector2 p)
        {
            var it = ItemAt(p);
            WakeAll();
            if (it == null) return new Shot { kind = ShotKind.Miss };
            if (Cfg.Living(it.t)) return new Shot { kind = ShotKind.Bounce, it = it };
            if (it.t == 'T') { Explode(it); return new Shot { kind = ShotKind.Boom, it = it }; }
            if (it.t == 'X') return new Shot { kind = ShotKind.Clang, it = it };
            it.hits++;
            if (it.hits >= Cfg.Hp(it.t)) { Remove(it, "break"); return new Shot { kind = ShotKind.Break, it = it }; }
            return new Shot { kind = ShotKind.Crack, it = it };
        }

        void Explode(Item tnt)
        {
            if (!tnt.alive) return;
            var c = tnt.rb.position;
            Remove(tnt, "boom");
            OnBoom?.Invoke(tnt, c);
            foreach (var it in items)
            {
                if (!it.alive) continue;
                var p = it.rb.position; var d = p - c; float dist = d.magnitude;
                int ext = it.gw; var at = p;
                if (it.vert)
                {
                    // a post: measure to the nearest point along its length, and it is only one cell across
                    var axis = (Vector2)(Quaternion.Euler(0, 0, it.rb.rotation) * Vector3.up);
                    float along = Mathf.Clamp(Vector2.Dot(c - p, axis), -it.h / 2, it.h / 2);
                    at = p + axis * along; d = at - c; dist = d.magnitude; ext = 1;
                }
                if (dist > Cfg.BlastRadius + ext / 2f) continue;
                if (it.t == 'T') { if (!pending.Exists(q => q.it == it)) pending.Add((it, time + 0.12f)); continue; }
                if (Cfg.Shatters(it.t) && !it.vert && dist < Cfg.BlastShatter + (ext - 1) / 2f) { Remove(it, "blast"); continue; }
                float k = Mathf.Max(0, 1 - dist / (Cfg.BlastRadius + ext / 2f));
                var n = dist > 0.01f ? d / dist : Vector2.up;
                float m = it.rb.mass;
                it.rb.WakeUp();
                it.rb.AddForceAtPosition(new Vector2(n.x * Cfg.BlastSpeed * k * m, (n.y * Cfg.BlastSpeed * k + Cfg.BlastLift * k) * m), at, ForceMode2D.Impulse);   // a post is pushed where the blast reaches it, so it tips
                // fixed spin per item: the same shot always gives the same result
                float ang = ((it.id * 37 % 11) / 10f - 0.5f) * 2 * k * m;
                if (it.rb.inertia > 0) it.rb.angularVelocity += ang / it.rb.inertia * Mathf.Rad2Deg;
            }
            WakeAll();
        }

        public int MonstersLeft { get { int n = 0; foreach (var it in items) if (it.t == 'M' && it.alive && !it.off) n++; return n; } }
        public bool DuckLost { get { foreach (var it in items) if (it.t == 'F' && (!it.alive || it.off)) return true; return false; } }
        public bool AnyPending => pending.Count > 0;

        // ---- undo ----
        public struct Snap { public bool alive, off; public int hits; public Vector2 p; public float a; }
        public Snap[] Snapshot()
        {
            var s = new Snap[items.Count];
            for (int i = 0; i < items.Count; i++) { var it = items[i]; s[i] = new Snap { alive = it.alive, off = it.off, hits = it.hits, p = it.alive ? it.rb.position : Vector2.zero, a = it.alive ? it.rb.rotation : 0 }; }
            return s;
        }
        public static Board Restore(Board old, Snap[] snap, Transform parent)
        {
            string codes = old.codes;
            old.Dispose();
            var b = new Board(codes, parent);
            for (int i = 0; i < b.items.Count; i++)
            {
                var it = b.items[i]; var s = snap[i];
                it.hits = s.hits; it.off = s.off;
                if (!s.alive) { it.alive = false; Kill(it.go); continue; }
                it.rb.position = s.p; it.rb.rotation = s.a; it.go.transform.SetPositionAndRotation(s.p, Quaternion.Euler(0, 0, s.a));
            }
            Physics2D.SyncTransforms();
            return b;
        }

        public void Dispose() { if (root) Kill(root); CloseWorld(scene); }

        // works in play mode and in the editor's level checker
        public static void Kill(GameObject go)
        {
            if (!go) return;
            go.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(go); else UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
