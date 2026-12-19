using System;
using System.Collections.Generic;
using UnityEngine;

namespace MonsterTower
{
    // Sounds are synthesised at start-up (no audio files, no download cost), matching the prototype.
    public class Sfx : MonoBehaviour
    {
        const int Rate = 22050;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource[] voices; int next;
        static System.Random rng = new System.Random(7);

        void Awake()
        {
            voices = new AudioSource[8];
            for (int i = 0; i < voices.Length; i++) { voices[i] = gameObject.AddComponent<AudioSource>(); voices[i].playOnAwake = false; }
            Make("fire", 0.3f, b => { Noise(b, 0, 0.18f, 0.35f, 900); Tone(b, 0, 160, 60, 0.18f, 1, 0.3f); });
            Make("wood", 0.2f, b => { Noise(b, 0, 0.12f, 0.5f, 2600); Tone(b, 0, 320, 140, 0.1f, 2, 0.06f); });
            Make("crack", 0.15f, b => { Tone(b, 0, 2200, 1800, 0.08f, 1, 0.12f); Tone(b, 0.03f, 3100, 2600, 0.06f, 0, 0.08f); });
            Make("ice", 0.3f, b => { for (int i = 0; i < 4; i++) Tone(b, i * 0.03f, 2400 + i * 400, 1800, 0.12f, 0, 0.07f); });
            Make("boom", 0.7f, b => { Noise(b, 0, 0.6f, 0.7f, 500); Tone(b, 0, 120, 40, 0.5f, 0, 0.45f); });
            Make("bonk", 0.2f, b => Tone(b, 0, 420, 180, 0.14f, 1, 0.18f));
            Make("thud", 0.2f, b => Tone(b, 0, 110, 50, 0.16f, 0, 0.3f));
            Make("clang", 0.35f, b => { Tone(b, 0, 1400, 1300, 0.3f, 0, 0.12f); Tone(b, 0, 2100, 1950, 0.25f, 0, 0.07f); });
            Make("boing", 0.3f, b => Tone(b, 0, 300, 700, 0.25f, 0, 0.18f));
            Make("whoosh", 0.32f, b => Noise(b, 0, 0.3f, 0.15f, 1800));
            Make("laugh", 0.35f, b => { for (int i = 0; i < 3; i++) Tone(b, i * 0.11f, 700, 520, 0.08f, 1, 0.08f); });
            Make("quack", 0.25f, b => { Tone(b, 0, 500, 380, 0.09f, 3, 0.08f); Tone(b, 0.12f, 480, 360, 0.09f, 3, 0.08f); });
            Make("win", 0.6f, b => { float[] f = { 523, 659, 784, 1046 }; for (int i = 0; i < 4; i++) Tone(b, i * 0.09f, f[i], f[i], 0.22f, 1, 0.18f); });
            Make("lose", 0.7f, b => { float[] f = { 440, 392, 330 }; for (int i = 0; i < 3; i++) Tone(b, i * 0.14f, f[i], f[i] * 0.97f, 0.25f, 1, 0.15f); });
            for (int k = 0; k < 5; k++) { int kk = k; Make("squeal" + k, 0.3f, b => { float f = 700 + kk * 70; Tone(b, 0, f, f * 1.8f, 0.25f, 0, 0.12f); }); }
            for (int n = 2; n <= 5; n++) { int nn = n; Make("combo" + n, 0.5f, b => { for (int i = 0; i < nn; i++) Tone(b, i * 0.06f, 660 + i * 120, 700 + i * 120, 0.12f, 1, 0.14f); }); }
        }

        void Make(string name, float len, Action<float[]> fill)
        {
            var buf = new float[Mathf.CeilToInt(len * Rate)];
            fill(buf);
            for (int i = 0; i < buf.Length; i++) buf[i] = Mathf.Clamp(buf[i], -1, 1);
            var c = AudioClip.Create(name, buf.Length, 1, Rate, false); c.SetData(buf, 0); clips[name] = c;
        }
        // wave: 0 sine, 1 triangle, 2 square, 3 saw
        static void Tone(float[] b, float delay, float f0, float f1, float dur, int wave, float vol)
        {
            int s0 = (int)(delay * Rate), n = (int)(dur * Rate); double ph = 0;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float k = i / (float)n, f = f0 * Mathf.Pow(Mathf.Max(30, f1) / f0, k);
                ph += f / Rate; float x = (float)(ph % 1.0);
                float v = wave == 0 ? Mathf.Sin(x * 2 * Mathf.PI) : wave == 1 ? 1 - 4 * Mathf.Abs(x - 0.5f) : wave == 2 ? (x < 0.5f ? 1 : -1) : 2 * x - 1;
                b[s0 + i] += v * vol * Mathf.Pow(0.001f / 1f, k) * 1.4f;
            }
        }
        static void Noise(float[] b, float delay, float dur, float vol, float cutoff)
        {
            int s0 = (int)(delay * Rate), n = (int)(dur * Rate); float y = 0, a = Mathf.Clamp01(2 * Mathf.PI * cutoff / Rate);
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float k = i / (float)n, x = (float)(rng.NextDouble() * 2 - 1) * (1 - k) * (1 - k);
                y += a * (x - y); b[s0 + i] += y * vol * 2f;
            }
        }

        public void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (!clips.TryGetValue(name, out var c)) return;
            var v = voices[next = (next + 1) % voices.Length];
            // a little pitch variety so repeated hits never sound copy-pasted
            v.pitch = pitch * (name.StartsWith("win") || name.StartsWith("lose") || name.StartsWith("combo") ? 1 : UnityEngine.Random.Range(0.93f, 1.07f));
            v.PlayOneShot(c, vol);
        }
        public void Later(string name, float delay) => StartCoroutine(PlayLater(name, delay));
        System.Collections.IEnumerator PlayLater(string n, float d) { yield return new WaitForSeconds(d); Play(n); }
    }
}
