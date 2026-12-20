using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MonsterTower
{
    // Monster and duck drawing. The picture IS the physics body: same place, same angle, every frame, and the
    // body has the monster's own outline (Board.Shape), so what you see touching is what touches. On top of
    // that only the face acts: expressions, blinks, breathing at rest, a small squash on landing, dizzy stars.
    public partial class Game
    {
        readonly Dictionary<int, Mon> mons = new Dictionary<int, Mon>();

        class Mon
        {
            public Item it; public string kind; public bool duck;
            public Transform root; public SpriteRenderer a, b, shadow; public SpriteRenderer[] orbit;
            public UnityEngine.Rendering.SortingGroup group; public int rank;   // each monster sorts as one piece, ties broken by rank
            public float fade = 1;                              // face crossfade
            public float sq, sqV;                               // squash (-) / stretch (+), spring
            public float tilt, tiltV;                           // drawn lean in degrees, spring
            public float flip = 1, flipV, flipTo = 1;           // turning around, spring on x scale
            public float hop, hopV;                             // little jumps, in cells
            public float nextAct, actT = 9; public int act;     // idle habits
            public float dizzy, startle, flash, seed;
            public float prevVy;
            public Sprite cur;                                  // the face being shown (a blink covers it briefly)
            public float slip, slipDir, air;                          // lost its footing: slid onto its back
            public float nextBlink = 1 + Random.value * 3, blinkLeft, breathT;
            public string faceNow = "", facePend = ""; public float faceHeld = 9, pendT, calmT; public bool moving;   // expression state: changes only when a new mood lasts
            public float delay, drop = -1, dropV, fadeIn = 1;   // entrance: a short fade where it stands
            public bool falling, gone; public Vector2 fp, fv; public float fRot, fSpin, fT, trail;
        }

        void ClearMons() { foreach (var m in mons.Values) if (m.root) Destroy(m.root.gameObject); mons.Clear(); }

        void BuildMons(bool fresh)
        {
            ClearMons();
            foreach (var it in board.items)
            {
                if (!it.alive || !Cfg.Living(it.t)) continue;
                var m = new Mon { it = it, duck = it.t == 'F', seed = Random.value * 10, nextAct = 1.5f + Random.value * 3 };
                if (!m.duck) m.kind = monsterKinds[monOrd[it.id] % monsterKinds.Length];
                var go = new GameObject(m.duck ? "Duck" : "Monster " + m.kind); go.transform.SetParent(transform, false); m.root = go.transform;
                m.shadow = NewSR("shadow", 0); m.shadow.transform.SetParent(m.root, false); m.shadow.sprite = Art.Shadow;
                m.a = NewSR("face", 0); m.a.transform.SetParent(m.root, false);
                m.b = NewSR("face2", 0); m.b.transform.SetParent(m.root, false);
                if (flashMat) { m.a.sharedMaterial = flashMat; m.b.sharedMaterial = flashMat; }
                m.orbit = new SpriteRenderer[3];
                for (int i = 0; i < 3; i++) { m.orbit[i] = NewSR("dizzy", 0); m.orbit[i].transform.SetParent(m.root, false); m.orbit[i].sprite = Art.Get("fx", "star"); }
                m.group = go.AddComponent<UnityEngine.Rendering.SortingGroup>();
                m.shadow.sortingOrder = 0; m.a.sortingOrder = 1; m.b.sortingOrder = 2;
                m.a.sprite = m.cur = Face(m, ""); m.breathT = Random.value * 10;
                var p = it.rb.position;
                if (fresh) { m.delay = (p.y * 0.09f + p.x * 0.015f + 0.18f) * 0.38f + 0.12f; m.fadeIn = 0; }
                if (it.off) m.gone = true;
                mons[it.id] = m;
            }
            int r = 0; foreach (var m in mons.Values.OrderBy(x => x.it.rb.position.x)) m.rank = r++;
        }

        Sprite Face(Mon m, string f)
        {
            if (m.duck) return Art.Get("monsters", f == "fall" || f == "dizzy" ? "duck_fall" : "duck") ?? Art.Get("monsters", "duck");
            return Art.Monster(m.kind, f);
        }

        // ---------- events from the game ----------
        void MonJolt(Item it, float amount)
        {
            if (!mons.TryGetValue(it.id, out var m)) return;
            m.startle = Mathf.Max(m.startle, 0.25f + amount * 0.3f);
        }
        void MonLand(Item it, float speed)
        {
            if (!mons.TryGetValue(it.id, out var m)) return;
            m.sqV -= Mathf.Min(1.2f, speed * 0.12f);
            if (speed > 3.5f) { var f = P(Feet(m)); Puffs(f.x, f.y, 4, new Color(1, 1, 1, 0.85f), 9 * S); }
            if (speed > 5) m.dizzy = Mathf.Max(m.dizzy, 1.4f);
        }
        void MonBonk(Item it, float fromX)
        {
            if (!mons.TryGetValue(it.id, out var m)) return;
            m.flash = 0.5f; m.dizzy = Mathf.Max(m.dizzy, 0.8f);
        }
        void MonsBrace() { }
        void MonFallOff(Item it) { if (mons.TryGetValue(it.id, out var m)) m.falling = true; }

        // where each picture's visible monster sits inside its image (x, y from the bottom, width, height in pixels),
        // measured from the art, so the picture can be scaled and placed to fill the body's outline exactly
        static readonly Dictionary<string, Vector4> Silhouette = new Dictionary<string, Vector4> {
            { "duck", new Vector4(18, 0, 140, 190) },
            { "mon_blue", new Vector4(11, 1, 153, 154) },
            { "mon_green", new Vector4(7, 2, 161, 186) },
            { "mon_mint", new Vector4(0, 3, 175, 193) },
            { "mon_orange", new Vector4(14, 0, 148, 161) },
            { "mon_pink", new Vector4(2, 1, 171, 195) },
            { "mon_purple", new Vector4(10, 2, 156, 155) },
            { "mon_red", new Vector4(0, 2, 176, 191) },
            { "mon_teal", new Vector4(1, 2, 173, 194) },
            { "mon_yellow", new Vector4(0, 0, 175, 196) } };

        Vector2 Up(Mon m) { float a = m.it.rb.rotation * Mathf.Deg2Rad; return new Vector2(-Mathf.Sin(a), Mathf.Cos(a)); }
        Vector2 Feet(Mon m) => m.it.rb.position - Up(m) * (m.it.h / 2);

        // ---------- every frame ----------
        void TickMons(float dt, bool cheer)
        {
            foreach (var m in mons.Values) TickMon(m, dt, cheer);
        }

        void TickMon(Mon m, float dt, bool cheer)
        {
            var it = m.it;
            if (m.gone || !it.alive) { m.root.gameObject.SetActive(false); return; }
            if (m.delay > 0) { m.delay -= dt; m.root.gameObject.SetActive(false); return; }
            m.root.gameObject.SetActive(true);
            m.flash = Mathf.Max(0, m.flash - dt * 5); m.dizzy = Mathf.Max(0, m.dizzy - dt); m.startle = Mathf.Max(0, m.startle - dt);

            // landing squash: a short, stiff spring, kept small so the picture never leaves the body
            m.sqV += -m.sq * 260 * dt; m.sqV *= Mathf.Exp(-18 * dt); m.sq = Mathf.Clamp(m.sq + m.sqV * dt, -0.07f, 0.05f);

            var vel = it.rb.linearVelocity; float angV = Mathf.Abs(it.rb.angularVelocity), ang = Mathf.Abs(Mathf.DeltaAngle(0, it.rb.rotation));
            if (m.prevVy < -1.6f && vel.y > m.prevVy * 0.3f) MonLand(it, -m.prevVy);
            m.prevVy = vel.y;
            // moving / still with hysteresis, so tiny physics jiggles never flip the face
            float sp = vel.magnitude; bool resting = sp < 0.3f && angV < 20;
            if (!m.moving && (sp > 2.2f || angV > 140 || m.falling)) m.moving = true;
            if (m.moving) { m.calmT = sp < 0.6f && angV < 35 && !m.falling ? m.calmT + dt : 0; if (m.calmT > 0.35f) m.moving = false; }
            string want = m.moving || m.startle > 0.4f ? "fall" : m.dizzy > 0.15f ? "dizzy" : (laughT > 0.2f || cheer) ? "laugh" : "";
            // a new expression must last a moment before it shows; a calmer one waits until the current one has been seen
            m.faceHeld += dt;
            if (want == m.faceNow) { m.pendT = 0; m.facePend = want; }
            else
            {
                if (want != m.facePend) { m.facePend = want; m.pendT = 0; }
                m.pendT += dt;
                bool stronger = Prio(want) > Prio(m.faceNow);
                if ((stronger && m.pendT > 0.08f) || (!stronger && m.faceHeld > 0.7f && m.pendT > 0.25f)) { m.faceNow = want; m.faceHeld = 0; }
            }
            string face = m.faceNow;
            m.blinkLeft -= dt;
            if (face == "" && resting && m.faceHeld > 1f)
            {
                m.nextBlink -= dt;
                if (m.nextBlink <= 0) { m.blinkLeft = 0.12f; m.nextBlink = 2.8f + Random.value * 3f; }
            }
            else m.blinkLeft = 0;
            SetFace(m, face, dt);

            float rate = face == "laugh" ? 7f : face == "dizzy" ? 4.5f : 2.1f, bDepth = face == "laugh" ? 0.035f : 0.022f;
            m.breathT += dt * rate;
            float breath = resting ? Mathf.Sin(m.breathT) * bDepth : 0;
            float sway = resting ? Mathf.Sin(m.breathT * 0.47f + m.seed) * (face == "dizzy" ? 0.035f : 0.01f) : 0;

            // ---- place the picture on the body: same angle, visible monster filling the outline, feet on the body's feet ----
            var spr = m.a.sprite; if (!spr) return;
            var sil = Silhouette.TryGetValue(m.duck ? "duck" : "mon_" + m.kind, out var v) ? v : new Vector4(0, 0, spr.rect.width, spr.rect.height);
            float ppu = spr.rect.height / spr.bounds.size.y;                                   // image pixels per world unit at scale 1
            float px = Mathf.Min(it.w / sil.z, it.h / sil.w);                                  // world units per image pixel
            float sy = px * ppu * (1 + m.sq), sx = px * ppu * (1 - m.sq * 0.6f) * m.flip;
            var up = Up(m); var right = new Vector2(up.y, -up.x);
            // image centre relative to the visible monster's bottom-centre, in image pixels
            float offX = spr.rect.width / 2 - (sil.x + sil.z / 2), offY = spr.rect.height / 2 - sil.y;
            var centre = Feet(m) + right * (offX * px * m.flip) + up * (offY * px * (1 + m.sq));
            float rot = it.rb.rotation;

            // sorting: above the blocks of its row; once it drops past the island's edge, behind the island
            int order = RowOrder(Feet(m).y + 0.05f) + 10 + m.rank;
            bool behind = it.off || (Mathf.Abs(it.rb.position.x - board.cols / 2f) > board.half - 0.05f && it.rb.position.y < 0.3f);
            m.group.sortingOrder = behind ? -55 : order;
            foreach (var sr in new[] { m.a, m.b })
            {
                sr.transform.position = centre; sr.transform.rotation = Quaternion.Euler(0, 0, rot);
                sr.transform.localScale = new Vector3(sx, sy, 1);
            }
            m.fadeIn = Mathf.Min(1, m.fadeIn + dt / 0.25f);
            m.b.color = new Color(1, 1, 1, (1 - m.fade) * m.fadeIn); m.b.enabled = m.fade < 1; m.a.color = new Color(1, 1, 1, m.fadeIn);
            Look(m.a, m.flash, breath, sway); Look(m.b, m.flash, breath, sway);

            // contact shadow only while it stands upright on something
            m.shadow.enabled = resting && ang < 12 && !behind;
            m.shadow.color = new Color(0.2f, 0.1f, 0.25f, 0.22f * m.fadeIn);
            m.shadow.transform.position = Feet(m) + new Vector2(0, 0.02f);
            m.shadow.transform.rotation = Quaternion.Euler(0, 0, rot);
            float sw = it.w * 0.85f * (1 - m.sq * 0.5f);
            m.shadow.transform.localScale = new Vector3(sw / Art.Shadow.bounds.size.x, 0.16f / Art.Shadow.bounds.size.y, 1);

            // dizzy stars circle the head
            float dz = Mathf.Clamp01(m.dizzy * 2);
            var head = (Vector2)it.rb.position + up * (it.h * 0.55f);
            for (int i = 0; i < 3; i++)
            {
                var o = m.orbit[i]; o.enabled = dz > 0.01f && !behind; if (!o.enabled) continue;
                float a = t * 5.5f + i * 2.094f, depth = Mathf.Sin(a);
                o.transform.position = head + right * (Mathf.Cos(a) * 0.36f) + up * (depth * 0.08f);
                float s = (0.16f + depth * 0.04f) * dz; o.transform.localScale = Vector3.one * (s / o.sprite.bounds.size.x);
                o.transform.rotation = Quaternion.Euler(0, 0, t * 200);
                o.sortingOrder = depth < 0 ? 3 : -1; o.color = new Color(1, 1, 1, dz);
            }
        }

        static int Prio(string f) => f == "fall" ? 3 : f == "dizzy" ? 2 : f == "laugh" ? 1 : 0;

        void SetFace(Mon m, string face, float dt)
        {
            var want = Face(m, face);
            if (want && want != m.cur)
            {
                m.b.sprite = m.cur; m.cur = want; m.fade = 0; m.blinkLeft = 0;
            }
            m.fade = Mathf.Min(1, m.fade + dt / 0.14f);
            m.a.sprite = m.blinkLeft > 0 ? Face(m, "blink") : m.cur;
        }

        void Look(SpriteRenderer sr, float f, float breathe, float sway)
        {
            if (!flashMat || !sr.sprite) return;
            sr.GetPropertyBlock(mpb); mpb.SetFloat("_Flash", f); mpb.SetFloat("_Breathe", breathe); mpb.SetFloat("_Sway", sway);
            mpb.SetFloat("_Live", 1); sr.SetPropertyBlock(mpb);
        }

        void Flash(SpriteRenderer sr, float f)
        {
            if (!flashMat) return;
            sr.GetPropertyBlock(mpb); mpb.SetFloat("_Flash", f); sr.SetPropertyBlock(mpb);
        }
    }
}
