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
        // Gameplay video: plays the given levels with their winning shots, aiming like a player, and saves every frame
        // at 30 fps game time (Time.captureFramerate), so the video is smooth however slow the capture is. Stops after `seconds`.
        public static void Video(int[] levels, string dir, float seconds) { var go = new GameObject("ShotRecorder"); var r = go.AddComponent<ShotRecorder>(); r.StartCoroutine(r.Vid(levels, dir, seconds)); }
        IEnumerator Vid(int[] levels, string dir, float seconds)
        {
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir)) System.IO.File.Delete(f);
            Game.ResetTutorial(); Time.captureFramerate = 30; int frame = 0, max = Mathf.RoundToInt(seconds * 30);
            System.Func<int, IEnumerator> wait = n => Frames(n, dir, () => frame++, () => frame >= max);
            foreach (int i in levels)
            {
                if (frame >= max) break;
                Game.I.LoadLevel(i);
                yield return wait(i == 0 ? 75 : 22);
                foreach (var tag in Levels.All[i].solution.Split(','))
                {
                    int id = int.Parse(tag.Substring(1)); int w = 0;
                    while (!Game.I.DebugReady && w < 240 && frame < max) { yield return wait(1); w++; }
                    var from = Game.I.DebugAimStart;
                    for (int k = 0; k <= 16 && frame < max; k++) { Game.I.DebugAim(id, from, k / 16f); yield return wait(1); }
                    yield return wait(4);
                    if (!Game.I.DebugFire(id)) break;
                    yield return wait(10);
                }
                int e = 0; while (!Game.I.DebugEnded && e < 240 && frame < max) { yield return wait(1); e++; }
                yield return wait(24);
            }
            Time.captureFramerate = 0;
            System.IO.File.WriteAllText(dir + "/done.txt", frame.ToString());
            Destroy(gameObject);
        }
        IEnumerator Frames(int n, string dir, System.Action next, System.Func<bool> full)
        {
            for (int i = 0; i < n && !full(); i++)
            {
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                int f = 0; next(); f = System.IO.Directory.GetFiles(dir, "*.jpg").Length;
                System.IO.File.WriteAllBytes($"{dir}/f{f:0000}.jpg", tex.EncodeToJPG(90)); Destroy(tex);
                yield return null;
            }
        }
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
