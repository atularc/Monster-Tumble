#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace MonsterTower
{
    // Editor-only: fires at an item and saves a strip of frames, to review animation timing.
    public class ShotRecorder : MonoBehaviour
    {
        public static void Run(int itemIndex, int frames, float every) { var go = new GameObject("ShotRecorder"); go.AddComponent<ShotRecorder>().StartCoroutine(go.GetComponent<ShotRecorder>().Go(itemIndex, frames, every)); }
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
