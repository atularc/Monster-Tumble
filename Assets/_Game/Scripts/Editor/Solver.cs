using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MonsterTower.EditorTools
{
    // Finds the fewest shots that clear a level in Unity's own physics (iterative deepening, every shot replayed from
    // the start so results match the game exactly). Updates par, balls and solution in levels.json.
    public static class Solver
    {
        const string Path = "Assets/_Game/Resources/levels.json";

        [UnityEditor.MenuItem("Monster Tower/4. Re-solve failing levels")]
        public static void Run()
        {
            EditorWorld.Use();
            var list = JsonUtility.FromJson<LevelList>(System.IO.File.ReadAllText(Path));
            var log = new System.Text.StringBuilder();
            for (int i = 0; i < list.levels.Length; i++)
            {
                var L = list.levels[i];
                var cur = L.solution.Split(',').Select(Id).ToList();
                if (Play(L.codes, cur, out _) == 1 && Robust(L.codes, cur) && Solve(L.codes, L.par - 1) == null) continue;
                var start = StartDrift(L.codes, out string mover);
                var best = Solve(L.codes, Mathf.Max(L.par + 2, 4));
                string line = $"L{i + 1}: old {L.solution} (par {L.par}) start drift {start:F3} {mover} -> " + (best == null ? "NO SOLUTION" : string.Join(",", best.Select(id => Tag(L.codes, id))) + " par " + best.Count);
                log.AppendLine(line); Debug.Log("[MT] " + line);
                if (best != null) { L.solution = string.Join(",", best.Select(id => Tag(L.codes, id))); L.par = best.Count; L.balls = L.par + 1; }
            }
            System.IO.File.WriteAllText(Path, JsonUtility.ToJson(list, true));
            System.IO.File.WriteAllText("Logs/solver.txt", log.ToString());
        }

        // try candidate levels from Logs/cands.txt ("maxDepth|codes" per line): par, solution and start drift for each
        public static void Candidates()
        {
            EditorWorld.Use();
            var log = new System.Text.StringBuilder();
            foreach (var line in System.IO.File.ReadAllLines("Logs/cands.txt"))
            {
                var parts = line.Split('|'); if (parts.Length < 2) continue;
                string codes = parts[1].Trim();
                float drift = StartDrift(codes, out string mover);
                var best = drift > 0.1f ? null : Solve(codes, int.Parse(parts[0]));
                int ones = 0;
                if (best != null) foreach (var it in Board.Parse(codes)) if (Play(codes, new List<int> { it.id }, out _) == 1) ones++;
                log.AppendLine($"{codes} | drift {drift:F3} | " + (best == null ? "none" : string.Join(",", best.Select(id => Tag(codes, id))) + " par " + best.Count + " oneShotWins " + ones));
                System.IO.File.WriteAllText("Logs/cands_out.txt", log.ToString());
            }
        }

        static int Id(string s) => int.Parse(s.Substring(1));
        static string Tag(string codes, int id) => Board.Parse(codes)[id].t.ToString() + id;

        public static float StartDrift(string codes, out string mover)
        {
            var b = new Board(codes); mover = "";
            try
            {
                var p0 = b.items.ToDictionary(it => it.id, it => it.rb.position);
                b.WakeAll(); for (int s = 0; s < 180; s++) b.Tick();
                float d = 0;
                foreach (var it in b.items) { float x = it.alive ? Vector2.Distance(it.rb.position, p0[it.id]) : 9; if (x > d) { d = x; mover = it.t + it.id.ToString(); } }
                return d;
            }
            finally { b.Dispose(); }
        }

        // 1 = win, 0 = not yet, -1 = lost (duck fell) or invalid shot. alive = targets left afterwards.
        public static float LastSpin;   // longest a monster spun on the spot in the last Play
        public static int Play(string codes, List<int> shots, out List<int> targets, int history = 0, int flight = 0, int pre = 0)
        {
            for (int h = 0; h < history; h++) { var d = new Board(codes); for (int s = 0; s < 3 + h * 7; s++) d.Tick(); d.Dispose(); }
            var b = new Board(codes); targets = new List<int>();
            try
            {
                // same as the game: everything starts asleep and still, the first shot wakes it
                // as in the game: the level sits for a while before the first shot, and every ball takes time to fly
                for (int s = 0; s < pre; s++) b.Tick();
                foreach (var id in shots)
                {
                    var it = b.items[id];
                    if (!it.alive || it.off) return -1;
                    for (int s = 0; s < flight; s++) b.Tick();
                    if (!it.alive || it.off) return -1;
                    b.Shoot(it.rb.position);
                    for (int s = 0; s < 600 && !(s > 18 && b.Settled); s++) b.Tick();
                    if (b.DuckLost) return -1;
                }
                if (b.MonstersLeft == 0) return 1;
                foreach (var it in b.items) if (it.alive && !it.off && it.t != 'M' && it.t != 'F' && it.t != 'X' && it.rb.position.y > -0.5f) targets.Add(it.id);
                return 0;
            }
            finally { LastSpin = b.worstSpin; b.Dispose(); }
        }

        // like Play, and also how many monsters and other pieces are still on the island afterwards
        public static int PlayCount(string codes, List<int> shots, out int left, out int pieces)
        {
            var b = new Board(codes); left = 0; pieces = 0;
            try
            {
                foreach (var id in shots)
                {
                    var it = b.items[id];
                    if (!it.alive || it.off) return -1;
                    b.Shoot(it.rb.position);
                    for (int s = 0; s < 600 && !(s > 18 && b.Settled); s++) b.Tick();
                }
                left = b.MonstersLeft;
                foreach (var it in b.items) if (it.alive && !it.off && it.t != 'M') pieces++;
                return left == 0 ? 1 : 0;
            }
            finally { b.Dispose(); }
        }

        // the same shots must win whatever ran before them in this physics world
        // the same shots must win whatever ran before them, however long the level sat and the ball flew
        public static bool Robust(string codes, List<int> shots) =>
            Play(codes, shots, out _, 1) == 1 && Play(codes, shots, out _, 2) == 1 && Play(codes, shots, out _, 3) == 1 &&
            Play(codes, shots, out _, 0, 24, 150) == 1 && Play(codes, shots, out _, 0, 36, 300) == 1 && Play(codes, shots, out _, 1, 48, 90) == 1;

        static List<int> Solve(string codes, int maxDepth)
        {
            for (int d = 1; d <= maxDepth; d++) { var r = Dfs(codes, new List<int>(), d); if (r != null) return r; }
            return null;
        }
        static List<int> Dfs(string codes, List<int> path, int depth)
        {
            int res = Play(codes, path, out var targets);
            if (res == 1) return path.Count == depth && Robust(codes, path) ? path : null;
            if (res < 0 || path.Count >= depth) return null;
            foreach (var t in targets)
            {
                var next = new List<int>(path) { t };
                var r = Dfs(codes, next, depth);
                if (r != null) return r;
            }
            return null;
        }
    }
}
