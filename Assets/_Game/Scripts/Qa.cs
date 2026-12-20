using System.Collections;
using UnityEngine;

namespace MonsterTower
{
    // Test mode for real builds: open the game with "?stress" in the address (optionally "&from=4&to=10&runs=3", level
    // numbers from 1) and it plays every level by itself with random shots — half by simulated finger drags through the
    // real touch code, half straight at random blocks, TNT often — and writes any error to the browser console as [QA-ERR].
    // It does nothing unless the address asks for it.
    public class Qa : MonoBehaviour
    {
        int errors; string where = "";
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void QaReport(string s);
        public static void Report(string s) => QaReport(s);
#else
        static void QaReport(string s) { }
        public static void Report(string s) { }
#endif

        public static void MaybeStart()
        {
            var url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url) || !url.Contains("stress")) return;
            int from = Arg(url, "from", 1) - 1, to = Arg(url, "to", Levels.All.Length), runs = Arg(url, "runs", 3);
            new GameObject("QA").AddComponent<Qa>().StartCoroutine(FindFirstObjectByType<Qa>().Run(from, to, runs));
        }
        static int Arg(string url, string key, int def)
        {
            int i = url.IndexOf(key + "="); if (i < 0) return def;
            i += key.Length + 1; int j = i; while (j < url.Length && char.IsDigit(url[j])) j++;
            return int.TryParse(url.Substring(i, j - i), out var v) ? v : def;
        }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            errors++; var line = "[QA-ERR] " + where + " " + type + ": " + msg + "\n" + stack; Debug.Log(line); QaReport(line);
        }

        IEnumerator Run(int from, int to, int runs)
        {
            Application.logMessageReceived += OnLog;
            var rnd = new System.Random(1234);
            yield return new WaitForSecondsRealtime(3f);
            Time.timeScale = Arg(Application.absoluteURL ?? "", "speed", 3);
            var g = Game.I;
            for (int lv = Mathf.Max(0, from); lv < Mathf.Min(to, Levels.All.Length); lv++)
            {
                for (int run = 0; run < runs; run++)
                {
                    where = "L" + (lv + 1) + " run" + run; QaReport("[QA] " + where); Debug.Log("[QA] " + where);
                    g.LoadLevel(lv);
                    yield return new WaitForSeconds(1.2f);
                    for (int shot = 0; shot < 6 && !g.DebugEnded && g.QaBalls > 0; shot++)
                    {
                        float w = 0; while (!g.DebugReady && w < 5) { w += Time.deltaTime; yield return null; }
                        where = "L" + (lv + 1) + " run" + run + " shot" + shot;
                        if ((run + shot) % 2 == 0)
                        {
                            // a finger drag through the real touch code
                            var a = new Vector2(Screen.width * (0.3f + (float)rnd.NextDouble() * 0.4f), Screen.height * (0.15f + (float)rnd.NextDouble() * 0.15f));
                            var b = a + new Vector2(((float)rnd.NextDouble() - 0.5f) * Screen.width * 0.5f, ((float)rnd.NextDouble() - 0.3f) * Screen.height * 0.3f);
                            Game.TestTouch = new Touch { fingerId = 9, position = a, phase = TouchPhase.Began }; yield return null;
                            for (int k = 1; k <= 12; k++) { Game.TestTouch = new Touch { fingerId = 9, position = Vector2.Lerp(a, b, k / 12f), phase = TouchPhase.Moved }; yield return null; }
                            Game.TestTouch = new Touch { fingerId = 9, position = b, phase = TouchPhase.Ended }; yield return null;
                            Game.TestTouch = null; yield return null;
                        }
                        else
                        {
                            int t = g.QaTarget(rnd);
                            if (t < 0) break;
                            g.DebugFire(t);
                        }
                        yield return new WaitForSeconds(1.4f);
                    }
                    yield return new WaitForSeconds(1.5f);
                }
            }
            Time.timeScale = 1;
            Debug.Log("[QA] DONE levels " + (from + 1) + "-" + to + " errors=" + errors); QaReport("[QA] DONE levels " + (from + 1) + "-" + to + " errors=" + errors);
            Application.logMessageReceived -= OnLog;
        }
    }
}
