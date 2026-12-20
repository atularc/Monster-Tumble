using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MonsterTower.EditorTools
{
    // Dense towers the way Angry Birds builds them: thin boards and poles, small cubes, stone caps, several floors with
    // monsters standing in the rooms and on the roof. Every piece rests exactly on the one below it (the start-drift
    // check rejects anything that would move before the first shot). Pieces use the free code "T:x,y,w,h".
    public static class Dense
    {
        const float Thick = 0.26f, Pole = 0.3f, Cube = 0.5f, Cap = 0.45f, MonGap = 1.1f;

        class B
        {
            public readonly List<string> items = new List<string>();
            public readonly List<(float x, float y)> mons = new List<(float, float)>();
            public void Put(char t, float x, float y, float w, float h) =>
                items.Add($"{t}:{F(x)},{F(y)},{F(w)},{F(h)}");
            static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        // d = 0..1: how hard (more floors, tougher materials, more monsters)
        public static string Make(int seed, float d)
        {
            var r = new System.Random(seed);
            var b = new B();
            float Roll() => (float)r.NextDouble();
            char Hard(float pStone, float pIce) { float x = Roll(); return x < pStone ? 'S' : x < pStone + pIce ? 'I' : 'W'; }
            float pS = Mathf.Lerp(0.05f, 0.4f, d), pI = Mathf.Lerp(0.15f, 0.3f, d);

            // one or two towers side by side (two more often when hard), each 2 to 3 rooms wide
            int towers = Roll() < Mathf.Lerp(0.25f, 0.7f, d) ? 2 : 1;
            float x0 = 0.1f;
            for (int tw = 0; tw < towers; tw++)
            {
                int rooms = towers == 1 ? 2 + (Roll() < 0.5f ? 1 : 0) : 1 + (Roll() < 0.55f ? 1 : 0);
                int floors = Mathf.Clamp(2 + (Roll() < d ? 1 : 0) + (Roll() < d * 0.6f ? 1 : 0) - (towers == 2 && tw == 1 && Roll() < 0.5f ? 1 : 0), 1, 4);
                // room widths: wide enough for a monster, sometimes a narrow one for a cube stack
                var widths = new List<float>();
                for (int i = 0; i < rooms; i++) widths.Add(Roll() < 0.75f ? MonGap + 0.1f * r.Next(3) : 0.6f);
                // the support columns sit between and around the rooms
                var colX = new List<float> { x0 };
                foreach (var w in widths) colX.Add(colX.Last() + Pole + w);
                float y = 0;
                int f;
                for (f = 0; f < floors; f++)
                {
                    float h = Roll() < 0.5f ? 1.3f : 1.5f;
                    char poleMat = Roll() < pI ? 'I' : 'W';
                    // supports, each reaching exactly y + h
                    for (int c = 0; c < colX.Count; c++)
                    {
                        float cx = colX[c] + Pole / 2;
                        float kind = Roll();
                        if (kind < 0.35f)
                        {
                            // a foot cube with a pole on it
                            b.Put(Hard(pS + 0.2f, 0.1f), cx - Cube / 2, y, Cube, Cube);
                            b.Put(poleMat, cx - Pole / 2, y + Cube, Pole, h - Cube);
                        }
                        else if (kind < 0.55f && Mathf.Abs(h - 1.5f) < 0.01f)
                        {
                            // three small cubes stacked
                            for (int k = 0; k < 3; k++) b.Put(Hard(pS, pI), cx - Cube / 2, y + k * Cube, Cube, Cube);
                        }
                        else b.Put(poleMat, cx - Pole / 2, y, Pole, h);
                    }
                    // what stands in each room
                    for (int i = 0; i < widths.Count; i++)
                    {
                        float left = colX[i] + Pole, w = widths[i], mid = left + w / 2;
                        if (w >= MonGap - 0.01f)
                        {
                            float roll = Roll();
                            if (f > 0 && roll < 0.55f + 0.2f * d) b.mons.Add((mid - Cfg.MonW / 2, y));   // never on the ground floor: boxed in, it can never fall off
                            else if (roll < 0.6f) b.Put('T', mid - 0.275f, y, 0.55f, 0.55f);
                            else if (roll < 0.8f) b.Put(Hard(pS, pI), mid - Cube / 2, y, Cube, Cube);
                        }
                        else if (Roll() < 0.6f) { b.Put('W', mid - 0.2f, y, 0.4f, 0.4f); }
                    }
                    // the board on top: one long board, or two meeting over a middle support
                    float bx0 = colX[0] - 0.04f, bx1 = colX.Last() + Pole + 0.04f;
                    char bm = Roll() < pS * 0.6f ? 'S' : Roll() < pI * 0.5f ? 'I' : Roll() < 0.08f * d ? 'X' : 'W';
                    if (colX.Count >= 3 && Roll() < 0.4f)
                    {
                        int m = colX.Count / 2; float split = colX[m] + Pole / 2;
                        b.Put(bm, bx0, y + h, split - bx0 - 0.01f, Thick);
                        b.Put(Roll() < 0.5f ? bm : 'W', split + 0.01f, y + h, bx1 - split - 0.01f, Thick);
                    }
                    else b.Put(bm, bx0, y + h, bx1 - bx0, Thick);
                    y += h + Thick;
                    // the next floor is sometimes one room narrower
                    if (colX.Count > 2 && Roll() < 0.3f) { if (Roll() < 0.5f) { colX.RemoveAt(0); widths.RemoveAt(0); } else { colX.RemoveAt(colX.Count - 1); widths.RemoveAt(widths.Count - 1); } }
                }
                // roof: caps at the ends, monsters between, sometimes a steel or stone weight
                float rx0 = colX[0] - 0.04f, rx1 = colX.Last() + Pole + 0.04f;
                b.Put(Roll() < 0.5f ? 'S' : 'W', rx0, y, Cap, Cap);
                b.Put(Roll() < 0.5f ? 'S' : 'W', rx1 - Cap, y, Cap, Cap);
                float free = rx1 - rx0 - 2 * Cap;
                if (free >= 2 * MonGap + 0.2f) { b.mons.Add((rx0 + Cap + 0.1f, y)); b.mons.Add((rx1 - Cap - 0.1f - Cfg.MonW, y)); }
                else if (free >= MonGap) b.mons.Add(((rx0 + rx1) / 2 - Cfg.MonW / 2, y));
                else if (free > 0.5f) b.Put(Roll() < 0.3f * d ? 'X' : 'W', (rx0 + rx1) / 2 - 0.22f, y, 0.44f, 0.44f);
                x0 = rx1 + 0.35f + 0.4f * Roll();
            }
            if (x0 > 8.2f) return null;   // too wide for the screen
            int want = Mathf.Clamp(2 + Mathf.RoundToInt(d * 3), 2, 5);
            if (b.mons.Count < 2) return null;
            var mons = b.mons.OrderBy(_ => r.Next()).Take(want).ToList();
            foreach (var (mx, my) in mons) b.Put('M', mx, my, Cfg.MonW, Cfg.MonH);
            return string.Join(" ", b.items);
        }

        // Candidates for a difficulty d: no movement at the start, a solution found by the beam search, and how often
        // random shooting wins. Appends codes|par|solution|randomWinRate|pieces|monsters|d|firstWins to Logs/dense.txt.
        // Stops after `seconds` so a call never blocks the editor for long; returns the next seed.
        public static int Run(int seed0, int count, float d, float seconds, string file = "Logs/dense.txt", int depth = 4)
        {
            EditorWorld.Use();
            var t0 = Time.realtimeSinceStartup; int seed = seed0;
            for (; seed < seed0 + count && Time.realtimeSinceStartup - t0 < seconds; seed++)
            {
                var codes = Make(seed, d);
                if (codes == null) continue;
                if (Solver.StartDrift(codes, out _) > 0.1f) continue;
                var sol = Fortress.Beam(codes, depth, 4, out int firstWins);
                if (sol == null) continue;
                if (Solver.LastSpin > 0.5f) continue;
                float rate = Fortress.RandomWinRate(codes, sol.Count, 16, seed);   // with exactly as many balls as the level gives
                int monsters = codes.Split(' ').Count(c => c[0] == 'M');
                string tags = string.Join(",", sol.Select(id => Board.Parse(codes)[id].t.ToString() + id));
                System.IO.File.AppendAllText(file, $"{codes}|{sol.Count}|{tags}|{rate:F3}|{codes.Split(' ').Length}|{monsters}|{d:F2}|{firstWins}\n");
            }
            return seed;
        }
    }
}
