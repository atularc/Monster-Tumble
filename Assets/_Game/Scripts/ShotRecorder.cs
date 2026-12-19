#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace MonsterTower
{
    // Editor-only: fires at an item and saves a strip of frames, to review animation timing.
    public class ShotRecorder : MonoBehaviour
    {
        public static void Run(int itemIndex, int frames, float every) { var go = new GameObject("ShotRecorder"); go.AddComponent<ShotRecorder>().StartCoroutine(go.GetComponent<ShotRecorder>().Go(itemIndex, frames, every)); }
        // plays every level with its solution, saving frames: Logs/play/LNN_kk.png, and a summary in Logs/play/result.txt
        public static void PlayAll(int from = 0, int to = 25) { var go = new GameObject("ShotRecorder"); var r = go.AddComponent<ShotRecorder>(); r.StartCoroutine(r.All(from, to)); }
        IEnumerator Snap(string path)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG()); Destroy(tex);
        }
        IEnumerator All(int from, int to)
        {
            System.IO.Directory.CreateDirectory("Logs/play");
            foreach (var f in System.IO.Directory.GetFiles("Logs/play")) System.IO.File.Delete(f);
            var log = new System.Text.StringBuilder();
            for (int i = from; i < to && i < Levels.All.Length; i++)
            {
                var L = Levels.All[i]; Game.I.LoadLevel(i);
                int k = 0; string P(int n) => $"Logs/play/L{i + 1:00}_{n:00}.png";
                yield return new WaitForSecondsRealtime(2.4f);
                yield return Snap(P(k++));
                foreach (var tag in L.solution.Split(','))
                {
                    float w = 0; while (!Game.I.DebugReady && w < 10) { w += Time.unscaledDeltaTime; yield return null; }
                    if (!Game.I.DebugFire(int.Parse(tag.Substring(1)))) break;
                    for (int f = 0; f < 8; f++) { yield return new WaitForSecondsRealtime(0.22f); yield return Snap(P(k++)); }
                }
                float t = 0; while (!Game.I.DebugEnded && t < 8) { t += Time.unscaledDeltaTime; yield return null; }
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Snap(P(k++));
                log.AppendLine($"L{i + 1}: {(Game.I.DebugEnded && Game.I.DebugLeft == 0 ? "WON" : "NOT WON, monsters left " + Game.I.DebugLeft)} after {t:F1}s wait");
                System.IO.File.WriteAllText("Logs/play/result.txt", log.ToString());
            }
            log.AppendLine("DONE"); System.IO.File.WriteAllText("Logs/play/result.txt", log.ToString());
            Destroy(gameObject);
        }

        IEnumerator Go(int item, int frames, float every)
        {
            System.IO.Directory.CreateDirectory("Logs/frames");
            foreach (var f in System.IO.Directory.GetFiles("Logs/frames")) System.IO.File.Delete(f);
            Game.I.DebugFire(item);
            for (int i = 0; i < frames; i++)
            {
                yield return new WaitForSecondsRealtime(every);
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                System.IO.File.WriteAllBytes($"Logs/frames/f{i:00}.png", tex.EncodeToPNG()); Destroy(tex);
            }
            Destroy(gameObject);
        }
    }
}
#endif
