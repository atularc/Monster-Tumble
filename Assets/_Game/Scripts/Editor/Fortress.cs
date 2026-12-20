using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MonsterTower.EditorTools
{
    // Builds big multi-storey fortresses (blocks on blocks on blocks), finds a short winning sequence for each with a
    // beam search in Unity's own physics, and keeps the ones that are real puzzles. Results go to Logs/fortress.txt.
    public static class Fortress
    {
        // One fortress: floors stacked on top of each other. Each floor is two rows of supports (stacked blocks, posts,
        // TNT, stone, ice, jelly, steel) under a row of planks; monsters stand on the planks between the next floor's
        // supports and on the roof. Codes: type, column, row, width (posts: height).
        public static string Make(int seed, int floors, int width)
        {
            var r = new System.Random(seed);
            var items = new List<string>();
            var occupied = new HashSet<(int, int)>();
            bool Free(int x, int y) => x >= 0 && x < 10 && y >= 0 && y < 10 && !occupied.Contains((x, y));
            void Put(char t, int x, int y, int w, bool post = false)
            {
                items.Add($"{(post ? 'P' : t)}{x}{y}{w}");
                if (post) for (int k = 0; k < w; k++) occupied.Add((x, y + k)); else for (int k = 0; k < w; k++) occupied.Add((x + k, y));
            }
            char Block(int floor)
            {
                int roll = r.Next(100);
                if (roll < 34) return 'W';
                if (roll < 50) return 'S';
                if (roll < 62) return 'I';
                if (roll < 70) return floor > 0 || r.Next(2) == 0 ? 'T' : 'W';
                if (roll < 80) return 'J';
                if (roll < 87) return 'X';
                return 'W';
            }
            int left = 0, right = width - 1;         // the floor's extent, inclusive
            var monsterSpots = new List<(int x, int y)>();
            for (int f = 0; f < floors; f++)
            {
                int y0 = f * 3, span = right - left + 1;
                if (span < 3) break;
                // supports: at both ends and every 2-4 columns between
                var cols = new List<int> { left };
                int c = left;
                while (true) { c += 2 + r.Next(3); if (c >= right) break; cols.Add(c); }
                if (cols.Last() != right) cols.Add(right);
                foreach (int x in cols)
                {
                    if (!Free(x, y0) || !Free(x, y0 + 1)) continue;
                    int kind = r.Next(100);
                    if (kind < 30) Put('W', x, y0, 2, true);                       // a post two rows tall
                    else { Put(Block(f), x, y0, 1); Put(Block(f), x, y0 + 1, 1); }  // two blocks stacked
                }
                // monsters on this floor's ground (between supports) once there is a floor under them
                if (f > 0)
                    for (int x = left; x <= right; x++)
                        if ((x <= left + 1 || x >= right - 1) && Free(x, y0) && Free(x, y0 + 1) && r.Next(100) < 55) monsterSpots.Add((x, y0));
                // the planks on top: split into runs of up to 9 (or a couple of shorter ones for weak points)
                int py = y0 + 2, start = left;
                while (start <= right)
                {
                    int len = Mathf.Min(right - start + 1, r.Next(100) < 35 ? 2 + r.Next(3) : 9);
                    if (right - (start + len - 1) == 1) len++;                      // never leave a one-cell plank
                    if (len >= 2) Put('W', start, py, Mathf.Min(9, len));
                    start += len;
                }
                // the next floor is narrower, or shifted, so the shape reads as a fortress
                int shrinkL = r.Next(3) == 0 ? 1 : 0, shrinkR = r.Next(3) == 0 ? 1 : 0;
                left += shrinkL; right -= shrinkR;
            }
            // the roof: monsters, sometimes a stone weight or TNT
            int roofY = Mathf.Min(floors, 3) * 3;
            if (roofY <= 9)
                for (int x = left; x <= right; x++)
                {
                    if (!Free(x, roofY)) continue;
                    int roll = r.Next(100);
                    bool edge = x <= left + 1 || x >= right - 1;
                    if (roll < (edge ? 60 : 22)) monsterSpots.Add((x, roofY));
                    else if (roll < 48) Put('S', x, roofY, 1);
                    else if (roll < 54) Put('T', x, roofY, 1);
                }
            // between 2 and 6 monsters, spread over different heights
            monsterSpots = monsterSpots.OrderBy(_ => r.Next()).Take(2 + r.Next(5)).ToList();
            if (monsterSpots.Count < 2) return null;
            foreach (var (x, y) in monsterSpots) Put('M', x, y, 1);
            return string.Join(" ", items);
        }

        // beam search: from the start, try every shot, keep the few states that knocked off the most monsters
        // (ties: fewest pieces left standing), go deeper. Returns a winning sequence or null.
        public static List<int> Beam(string codes, int maxDepth, int width, out int firstWins)
        {
            firstWins = 0;
            var beam = new List<List<int>> { new List<int>() };
            for (int d = 1; d <= maxDepth; d++)
            {
                var next = new List<(List<int> path, int left, int pieces)>();
                foreach (var path in beam)
                {
                    Solver.Play(codes, path, out var targets);
                    foreach (var t in targets)
                    {
                        var p = new List<int>(path) { t };
                        int res = Solver.PlayCount(codes, p, out int left, out int pieces);
                        if (d == 1 && res == 1) firstWins++;
                        if (res == 1 && Solver.Robust(codes, p)) return p;
                        if (res >= 0) next.Add((p, left, pieces));
                    }
                }
                beam = next.OrderBy(n => n.left).ThenBy(n => n.pieces).Take(width).Select(n => n.path).ToList();
                if (beam.Count == 0) return null;
            }
            return null;
        }

        // How often a player who just taps random blocks wins, with `shots` balls. A real puzzle scores near 0.
        public static float RandomWinRate(string codes, int shots, int samples, int seed)
        {
            var r = new System.Random(seed); int wins = 0;
            for (int s = 0; s < samples; s++)
            {
                var path = new List<int>();
                for (int k = 0; k < shots; k++)
                {
                    Solver.Play(codes, path, out var targets);
                    if (targets.Count == 0) break;
                    path.Add(targets[r.Next(targets.Count)]);
                    int res = Solver.PlayCount(codes, path, out _, out _);
                    if (res == 1) { wins++; break; }
                    if (res < 0) break;
                }
            }
            return wins / (float)samples;
        }

        // Hard levels: at least 2 shots, no single shot wins, and random tapping (par + 1 balls) rarely wins.
        // Logs/hard.txt: codes|par|solution|randomWinRate|pieces|floors
        public static void RunHard(int seed0, int count)
        {
            EditorWorld.Use();
            var log = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                int seed = seed0 + i, floors = 2 + seed % 2, width = 6 + (seed / 2) % 5;
                var codes = Make(seed, floors, width);
                if (codes == null) continue;
                if (Solver.StartDrift(codes, out _) > 0.1f) continue;
                var sol = Beam(codes, 4, 5, out int firstWins);
                if (sol == null || sol.Count < 2 || firstWins > 0) continue;
                float rate = RandomWinRate(codes, sol.Count + 1, 30, seed);
                if (rate > 0.4f) continue;
                string tags = string.Join(",", sol.Select(id => Board.Parse(codes)[id].t.ToString() + id));
                log.AppendLine($"{codes}|{sol.Count}|{tags}|{rate:F3}|{codes.Split(' ').Length}|{floors}");
                System.IO.File.WriteAllText("Logs/hard.txt", log.ToString());
            }
            log.AppendLine("DONE");
            System.IO.File.WriteAllText("Logs/hard.txt", log.ToString());
        }

        [UnityEditor.MenuItem("Monster Tower/5. Generate fortresses")]
        public static void Run() => Run(0, 200);

        public static void Run(int seed0, int count)
        {
            EditorWorld.Use();
            var log = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                int seed = seed0 + i, floors = 2 + seed % 2, width = 5 + (seed / 2) % 6;
                var codes = Make(seed, floors, width);
                if (codes == null) continue;
                int n = codes.Split(' ').Length;
                float drift = Solver.StartDrift(codes, out _);
                if (drift > 0.1f) continue;
                var sol = Beam(codes, 5, 5, out int firstWins);
                if (sol == null) continue;
                // a puzzle: no single shot wins on a big level, and the solution needs at least two shots
                string tags = string.Join(",", sol.Select(id => Board.Parse(codes)[id].t.ToString() + id));
                log.AppendLine($"{codes}|{sol.Count}|{tags}|{firstWins}|{n}|{floors}");
                System.IO.File.WriteAllText("Logs/fortress.txt", log.ToString());
            }
            log.AppendLine("DONE");
            System.IO.File.WriteAllText("Logs/fortress.txt", log.ToString());
        }
    }
}
