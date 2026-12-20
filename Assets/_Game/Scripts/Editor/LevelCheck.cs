using System.Collections.Generic;
using System.Text;
using System.Linq;
using UnityEngine;

namespace MonsterTower.EditorTools
{
    // Plays every level in Unity's own physics: it must stand still before the first shot, and the par solution
    // found by the simulator must clear it. Results go to the log and Logs/levelcheck.txt.
    public static class LevelCheck
    {
        [UnityEditor.MenuItem("Monster Tower/3. Check levels")]
        public static void Run()
        {
            EditorWorld.Use();
            var sb = new StringBuilder(); int bad = 0;
            var levels = JsonUtility.FromJson<LevelList>(System.IO.File.ReadAllText("Assets/_Game/Resources/levels.json")).levels;
            for (int i = 0; i < levels.Length; i++)
            {
                var L = levels[i]; string res = Check(L, out bool ok);
                if (!ok) bad++;
                sb.AppendLine($"L{i + 1} par {L.par} {(ok ? "ok  " : "FAIL")} {res}");
            }
            sb.AppendLine(bad == 0 ? "ALL LEVELS OK" : bad + " LEVELS FAILED");
            System.IO.File.WriteAllText("Logs/levelcheck.txt", sb.ToString());
            Debug.Log("[MT] level check\n" + sb);
        }

        static string Check(LevelDef L, out bool ok)
        {
            ok = false;
            float drift = Solver.StartDrift(L.codes, out string mover);
            if (drift > 0.1f) return $"moves at start ({mover} drifts {drift:F3})";
            int r = Solver.Play(L.codes, L.solution.Split(',').Select(s => int.Parse(s.Substring(1))).ToList(), out _);
            float spin = Solver.LastSpin;
            if (spin > 0.5f) return $"a monster spins on the spot for {spin:F1}s";
            ok = r == 1 && Solver.Robust(L.codes, L.solution.Split(',').Select(s => int.Parse(s.Substring(1))).ToList());
            return (ok ? "solution " + L.solution + " wins" : r < 0 ? "solution " + L.solution + " loses the duck" : "solution " + L.solution + " leaves monsters") + $" (start drift {drift:F3})";
        }
        static int Count(Board b, char t) { int n = 0; foreach (var it in b.items) if (it.t == t) n++; return n; }
    }
}
