using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MonsterTower
{
    // Monster and duck acting. The physics body decides where a monster is and whether it falls (the levels are
    // checked against that); this layer only decides how it looks while doing it: springy squash and stretch,
    // a body that leans and reacts instead of rotating like a crate, faces that blend, little idle habits,
    // a cartoon tumble when it falls off, and a drop-in entrance.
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
                if (fresh) m.delay = (p.y * 0.09f + p.x * 0.015f + 0.18f) * 0.38f + 0.12f; else m.drop = 0;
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
            if (!mons.TryGetValue(it.id, out var m) || m.falling) return;
            // no shake: a jolt only shows in the face
            m.startle = Mathf.Max(m.startle, 0.25f + amount * 0.3f);
        }
        void MonLand(Item it, float speed)
        {
            if (!mons.TryGetValue(it.id, out var m) || m.falling) return;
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

        void MonFallOff(Item it)
        {
            if (!mons.TryGetValue(it.id, out var m) || m.falling || m.gone) return;
            m.falling = true; m.fT = 0;
            m.fp = (Vector2)m.a.transform.position;                    // carry on exactly from where it is drawn
            m.fv = it.rb.linearVelocity;                               // and exactly how fast it was already going
            float side = Mathf.Sign(it.rb.position.x - board.cols / 2f); if (side == 0) side = 1;
            if (Mathf.Abs(m.fv.x) < 0.6f) m.fv.x = side * 0.6f;
            // it turns only as fast as its body was turning, heading over the edge: heavy bodies turn slowly
            float spin = Mathf.Clamp(it.rb.angularVelocity, -260, 260);
            if (Mathf.Abs(spin) < 90) spin = -side * 120;
            m.fSpin = spin; m.fRot = m.tilt;
        }

        // feet follow the drawn lean, not the physics spin, so a tumbling body still reads as a character on its feet
        Vector2 Feet(Mon m)
        {
            var it = m.it; float a = m.tilt * Mathf.Deg2Rad;
            return it.rb.position + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * (it.h / 2);
        }

        // ---------- every frame ----------
        void TickMons(float dt, bool cheer)
        {
            foreach (var m in mons.Values) TickMon(m, dt, cheer);
        }

        void TickMon(Mon m, float dt, bool cheer)
        {
            var it = m.it;
            if (m.gone || (!it.alive && !m.falling)) { m.root.gameObject.SetActive(false); return; }
            m.root.gameObject.SetActive(true);
            m.flash = Mathf.Max(0, m.flash - dt * 5); m.dizzy = Mathf.Max(0, m.dizzy - dt); m.startle = Mathf.Max(0, m.startle - dt);

            // squash spring and turn spring, shared by every state
            // heavy body: a stiff, well-damped squash (soft clay, not jelly)
            m.sqV += -m.sq * 220 * dt; m.sqV *= Mathf.Exp(-16 * dt); m.sq = Mathf.Clamp(m.sq + m.sqV * dt, -0.16f, 0.12f);

            float hgt = m.duck ? 1.12f : 1.55f;
            if (m.falling) { FallTick(m, dt, hgt); return; }

            // ---- entrance: drop in from above and land with a squash ----
            if (m.delay > 0) { m.delay -= dt; m.root.gameObject.SetActive(false); return; }
            float dropOff = 0;
            if (m.drop < 0) { m.drop = 0; m.fadeIn = 0; }
            if (m.drop > 0)
            {
                m.dropV -= 40 * dt; m.drop += m.dropV * dt;
                if (m.drop <= 0) { m.drop = 0; m.sqV -= 2.4f; var f = P(Feet(m)); Puffs(f.x, f.y, 3, new Color(1, 1, 1, 0.8f), 8 * S); }
                dropOff = m.drop;
            }

            // ---- what the body is doing ----
            var vel = it.rb.linearVelocity; float ang = Mathf.DeltaAngle(0, it.rb.rotation), angV = Mathf.Abs(it.rb.angularVelocity);
            if (m.prevVy < -1.6f && vel.y > m.prevVy * 0.3f && dropOff == 0) MonLand(it, -m.prevVy);
            m.prevVy = vel.y;
            bool tipping = Mathf.Abs(ang) > 14 || angV > 80, moving = vel.magnitude > 1.2f || tipping;

            string face = moving || m.startle > 0.2f ? "fall" : m.dizzy > 0 ? "dizzy" : (laughT > 0 || cheer) ? "laugh" : "";

            // ---- idle habits: a monster on solid ground every few seconds hops, wiggles, turns or stretches ----
            bool idle = face == "" && dropOff == 0 && ball == null;
            m.actT += dt;

            // weight shift: a slow lean onto one foot and back
            float actWiggle = 0;

            // laughing: bouncy hops on the spot, squashing on each landing
            // laughing: small heavy bounces, belly first

            if (m.hop > 0 || m.hopV > 0)
            {
                m.hopV -= 30 * dt; m.hop += m.hopV * dt;
                if (m.hop <= 0) { m.hop = 0; m.hopV = 0; m.sqV -= 1.2f; }
            }
            if (moving) { m.hop = 0; m.hopV = 0; }

            // ---- lean: follows the body when it really tips, otherwise stays upright and leans toward your aim ----
            float lean = 0;

            // a character never rolls like a wheel: on a slope it leans with it (up to ~35°) and scrambles,
            // arms flailing; it only spins once it is actually falling off (see FallTick)
            float scramble = 0;
            // losing its footing: once the surface under it slides away (or tips steeply) for a moment, it goes
            // down onto its back, feet pointing downhill, and rides the slope helplessly until it stops
            float slideV = Mathf.Abs(vel.x);
            if (slideV > 1.4f || Mathf.Abs(ang) > 28) m.slip = Mathf.Min(1, m.slip + dt * 4.5f);
            else if (vel.magnitude < 0.3f && Mathf.Abs(ang) < 10) m.slip = Mathf.Max(0, m.slip - dt * 1.6f);
            if (m.slip > 0.05f && slideV > 0.5f) m.slipDir = Mathf.Sign(vel.x);
            float onBack = -m.slipDir * 78 * Mathf.SmoothStep(0, 1, m.slip);   // feet swing downhill, head uphill
            float target = tipping || moving ? Mathf.Clamp(ang, -35, 35) + scramble : ang * 0.4f + lean + actWiggle;
            target = Mathf.Lerp(target, Mathf.Clamp(ang, -35, 35) + onBack, Mathf.SmoothStep(0, 1, m.slip));
            // thrown through the air (catapult, blast): nothing under it, so it tumbles with its body's real spin
            bool inAir = !it.col.IsTouchingLayers() && vel.magnitude > 1.5f;
            m.air = inAir ? Mathf.Min(1, m.air + dt * 8) : Mathf.Max(0, m.air - dt * 3);
            if (m.air > 0.5f) target = it.rb.rotation;

            float k = m.air > 0.5f ? 900 : tipping || moving ? 420 : 120;
            m.tiltV += Mathf.DeltaAngle(m.tilt, target) * k * dt; m.tiltV *= Mathf.Exp(-(tipping ? 22 : 12) * dt); m.tilt += m.tiltV * dt;

            // ---- blinking: only with a calm face; every few seconds, sometimes twice in a row ----
            m.blinkLeft -= dt;
            if (face == "" && !moving)
            {
                m.nextBlink -= dt;
                if (m.nextBlink <= 0) { m.blinkLeft = 0.11f; m.nextBlink = Random.value < 0.25f ? 0.24f : 2.4f + Random.value * 3.6f; }
            }
            else m.blinkLeft = 0;
            SetFace(m, face, dt);

            // ---- breathing: slow, about one breath every 3 s, faster and deeper when laughing; none while moving ----
            float rate = face == "laugh" ? 7f : face == "dizzy" ? 4.5f : 2.1f, bDepth = face == "laugh" ? 0.035f : 0.022f;
            m.breathT += dt * rate;
            float breath = moving ? 0 : Mathf.Sin(m.breathT) * bDepth;
            float sway = moving ? 0 : Mathf.Sin(m.breathT * 0.47f + m.seed) * (face == "dizzy" ? 0.035f : 0.01f);

            // ---- place it: feet on the surface, picture pivots at the feet ----
            var spr = m.a.sprite; if (!spr) return;
            float breathe = 0;
            float sc = hgt / spr.bounds.size.y, sy = sc * (1 + m.sq + breathe), sx = sc * (1 - m.sq * 0.6f - breathe) * m.flip;
            var feet = Feet(m) + new Vector2(0, dropOff + m.hop - 0.04f);
            float tr = m.tilt * Mathf.Deg2Rad; var up = new Vector2(-Mathf.Sin(tr), Mathf.Cos(tr));
            float drawnH = spr.bounds.size.y * Mathf.Abs(sy);
            var centre = feet + up * (drawnH / 2);
            // whole monster sorts as one piece: above the blocks of its row, and never tied with another monster
            int order = RowOrder(Feet(m).y + 0.05f) + 10 + m.rank;
            bool overEdge = Mathf.Abs(it.rb.position.x - board.cols / 2f) > board.half - 0.05f && Feet(m).y < -0.05f;
            if (overEdge) order = -55;
            m.group.sortingOrder = order;
            foreach (var sr in new[] { m.a, m.b })
            {
                sr.transform.position = centre; sr.transform.rotation = Quaternion.Euler(0, 0, m.tilt);
                sr.transform.localScale = new Vector3(sx, sy, 1);
            }
            m.fadeIn = Mathf.Min(1, m.fadeIn + dt / 0.25f);
            m.b.color = new Color(1, 1, 1, (1 - m.fade) * m.fadeIn); m.b.enabled = m.fade < 1; m.a.color = new Color(1, 1, 1, m.fadeIn);
            Look(m.a, m.flash, breath, sway); Look(m.b, m.flash, breath, sway);

            // contact shadow: grounds the monster, shrinks when it hops or drops in
            float air = Mathf.Clamp01((m.hop + dropOff) * 1.5f);
            m.shadow.enabled = !moving;
            m.shadow.color = new Color(0.2f, 0.1f, 0.25f, 0.22f * (1 - air) * m.fadeIn);
            var fs = Feet(m); m.shadow.transform.position = fs + new Vector2(0, 0.02f);
            m.shadow.transform.rotation = Quaternion.Euler(0, 0, m.tilt);
            float sw = (m.duck ? 0.7f : 0.85f) * (1 - air * 0.4f) * (1 - m.sq * 0.5f);
            m.shadow.transform.localScale = new Vector3(sw / Art.Shadow.bounds.size.x, 0.16f / Art.Shadow.bounds.size.y, 1);

            // dizzy stars circle the head
            float dz = Mathf.Clamp01(m.dizzy * 2);
            for (int i = 0; i < 3; i++)
            {
                var o = m.orbit[i]; o.enabled = dz > 0.01f; if (!o.enabled) continue;
                float a = t * 5.5f + i * 2.094f, depth = Mathf.Sin(a);
                o.transform.position = centre + up * (drawnH * 0.48f) + new Vector2(Mathf.Cos(a) * 0.36f, depth * 0.08f);
                float s = (0.16f + depth * 0.04f) * dz; o.transform.localScale = Vector3.one * (s / o.sprite.bounds.size.x);
                o.transform.rotation = Quaternion.Euler(0, 0, t * 200);
                o.sortingOrder = depth < 0 ? 3 : -1; o.color = new Color(1, 1, 1, dz);
            }
        }

        void StartAct(Mon m)
        {
            // quiet habits only: shift weight onto one side, or settle down with a small breath
            m.flipTo = Random.value < 0.5f ? -1 : 1; m.flip = 1;
            if (m.act == 0 || m.act == 2) m.act = 1;
            if (m.act == 3) m.sqV -= 0.6f;
        }

        void SetFace(Mon m, string face, float dt)
        {
            var want = Face(m, face);
            if (want && want != m.cur)
            {
                m.b.sprite = m.cur; m.cur = want; m.fade = 0; m.blinkLeft = 0;
            }
            m.fade = Mathf.Min(1, m.fade + dt / 0.1f);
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

        // ---- falling off: gravity takes it (same pull as the physics), it keeps its momentum and turns slowly,
        // and it drops behind the island, which hides it as it goes down ----
        void FallTick(Mon m, float dt, float hgt)
        {
            m.fT += dt;
            m.fv.y -= Cfg.Gravity * dt; m.fp += m.fv * dt;
            m.fRot += m.fSpin * dt;
            m.fSpin *= Mathf.Exp(-0.25f * dt);
            SetFace(m, "fall", dt);
            var spr = m.a.sprite; if (!spr) return;
            float sc = hgt / spr.bounds.size.y, sy = sc * (1 + m.sq), sx = sc * (1 - m.sq * 0.6f);
            foreach (var sr in new[] { m.a, m.b })
            {
                sr.transform.position = m.fp; sr.transform.rotation = Quaternion.Euler(0, 0, m.fRot);
                sr.transform.localScale = new Vector3(sx, sy, 1);
            }
            m.group.sortingOrder = -55;   // behind the island, in front of the sky
            m.a.color = Color.white; m.b.color = new Color(1, 1, 1, 1 - m.fade); m.b.enabled = m.fade < 1;
            Look(m.a, 0, 0, 0); Look(m.b, 0, 0, 0);
            m.shadow.enabled = false; foreach (var o in m.orbit) o.enabled = false;
            // gone once it has dropped out of the bottom of the picture
            if (m.fp.y < Wd(0, H).y - 2 || m.fT > 4) { m.gone = true; m.falling = false; m.root.gameObject.SetActive(false); }
        }
    }
}
