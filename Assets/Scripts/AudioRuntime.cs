// ============================================================
// AudioRuntime.cs
// Zero-asset audio: every sound effect in the scenario is
// synthesized procedurally at startup (white/brown noise, sines
// with envelopes, a music-box melody, bells, thunder). This means
// the project needs no downloaded audio files to be complete.
//
// Place at: Assets/Scripts/AudioRuntime.cs
// ============================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CuratorStudy
{
    /// <summary>Synthesizes all sound effects as AudioClips at runtime.</summary>
    public static class ProceduralAudio
    {
        const int SR = 22050; // 22.05 kHz keeps memory + CPU tiny

        static System.Random Rng(int seed) { return new System.Random(seed); }

        static AudioClip Build(string name, float seconds, Func<int, float> sample)
        {
            int n = Mathf.CeilToInt(seconds * SR);
            float[] data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i), -1f, 1f);
            AudioClip clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sin(float freq, float t) { return Mathf.Sin(2f * Mathf.PI * freq * t); }
        static float T(int i) { return i / (float)SR; }

        // ---------------- clip recipes ----------------

        public static AudioClip Click()       // short mechanical click
        {
            var r = Rng(11);
            return Build("Click", 0.06f, i => (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-i / 220f) * 0.5f);
        }

        public static AudioClip Beep()        // keypad confirmation beep
        {
            return Build("Beep", 0.09f, i => Sin(960f, T(i)) * Mathf.Exp(-i / 1600f) * 0.35f * Mathf.Clamp01(i / 120f));
        }

        public static AudioClip Error()       // harsh lock refusal buzz
        {
            return Build("Error", 0.34f, i =>
                (Sin(150f, T(i)) * 0.7f + Sin(112f, T(i)) * 0.3f) *
                (0.55f + 0.45f * Sin(9f, T(i))) * Mathf.Exp(-i / 7000f) * 0.45f);
        }

        public static AudioClip Success()     // rising 4-note arpeggio
        {
            float[] f = { 659f, 784f, 988f, 1319f };
            return Build("Success", 0.9f, i =>
            {
                int note = Mathf.Clamp(i / (int)(0.22f * SR), 0, 3);
                float tn = (i - note * 0.22f * SR) / (float)SR;
                return (Sin(f[note], tn) + 0.4f * Sin(f[note] * 2f, tn)) * Mathf.Exp(-tn * 4f) * 0.3f;
            });
        }

        public static AudioClip Unlock()      // heavy bolt + metallic ring
        {
            var r = Rng(23);
            return Build("Unlock", 0.6f, i =>
            {
                float t = T(i);
                float thump = (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-i / 900f) * 0.55f;
                float ring = (Sin(310f, t) * Mathf.Exp(-i / 7000f) * 0.35f + Sin(620f, t) * Mathf.Exp(-i / 3200f) * 0.12f);
                return thump + ring;
            });
        }

        public static AudioClip Thunder()     // rolling brown-noise rumble
        {
            var r = Rng(37);
            float brown = 0f; float[] carry = { 0f };
            return Build("Thunder", 3.4f, i =>
            {
                brown += (float)(r.NextDouble() * 2 - 1) * 0.025f;
                brown *= 0.997f;
                float env = Mathf.Clamp01(i / 1400f) * Mathf.Exp(-i / 46000f);
                // crude low-pass: average of running value and previous output
                carry[0] = (carry[0] + brown) * 0.5f;
                return carry[0] * env * 3.2f;
            });
        }

        public static AudioClip Rain()        // seamless looping hiss
        {
            var r = Rng(51);
            return Build("Rain", 4f, i =>
            {
                float wobble = 0.75f + 0.25f * Sin(0.25f, T(i)); // one cycle per 4 s -> seamless
                return (float)(r.NextDouble() * 2 - 1) * 0.09f * wobble;
            });
        }

        public static AudioClip Crackle()     // fireplace: pops + faint hiss
        {
            int n = (int)(3f * SR);
            float[] data = new float[n];
            var r = Rng(77);
            for (int i = 0; i < n; i++) data[i] = (float)(r.NextDouble() * 2 - 1) * 0.015f;
            for (int p = 0; p < 36; p++)                    // scattered pops
            {
                int start = r.Next(200, n - 400);
                float amp = 0.25f + (float)r.NextDouble() * 0.25f;
                for (int k = 0; k < 300 && start + k < n; k++)
                    data[start + k] += (float)(r.NextDouble() * 2 - 1) * amp * Mathf.Exp(-k / 60f);
            }
            AudioClip clip = AudioClip.Create("Crackle", n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip MusicBox()    // 9-note music-box melody
        {
            // An original little tune: A4 C5 E5 A5 G5 E5 C5 D5 E5 (then rest)
            float[] f = { 440f, 523.25f, 659.25f, 880f, 783.99f, 659.25f, 523.25f, 587.33f, 659.25f };
            float step = 0.55f, noteLen = 1.3f;
            float total = step * (f.Length - 1) + noteLen + 0.5f;
            return Build("MusicBox", total, i =>
            {
                float t = T(i), sum = 0f;
                for (int k = 0; k < f.Length; k++)
                {
                    float start = k * step, tn = t - start;
                    if (tn > 0f && tn < noteLen)
                        sum += (Sin(f[k], tn) + 0.35f * Sin(f[k] * 2f, tn) + 0.12f * Sin(f[k] * 4f, tn))
                               * Mathf.Exp(-tn * 3.2f) * 0.27f;
                }
                return sum;
            });
        }

        public static AudioClip Chime()       // single clock bell
        {
            return Build("Chime", 2.4f, i =>
            {
                float t = T(i);
                return Sin(523.25f, t) * Mathf.Exp(-i / 16000f) * 0.4f
                     + Sin(523.25f * 2.76f, t) * Mathf.Exp(-i / 7000f) * 0.16f
                     + Sin(523.25f * 5.4f, t) * Mathf.Exp(-i / 3000f) * 0.06f;
            });
        }

        public static AudioClip Paper()       // paper rustle
        {
            var r = Rng(101);
            return Build("Paper", 0.22f, i =>
                (float)(r.NextDouble() * 2 - 1) * (0.5f + 0.5f * Sin(300f, T(i))) * Mathf.Exp(-i / 260f) * 0.5f);
        }

        public static AudioClip RadioStatic() // radio squelch before voice lines
        {
            var r = Rng(131);
            return Build("RadioStatic", 0.5f, i =>
                (float)(r.NextDouble() * 2 - 1) * (0.3f + 0.7f * Mathf.Abs(Sin(40f, T(i)))) * 0.32f);
        }

        public static AudioClip Knock()       // knuckles on wood
        {
            return Build("Knock", 0.15f, i => Sin(185f, T(i)) * Mathf.Exp(-i / 900f) * 0.6f);
        }

        // Zone-specific impact sounds. The detainee's hit zones are tagged "Head", "Torso",
        // "UpperArm"/"Forearm", "Thigh"/"Shin"/"Foot". Each zone gets a different synth so
        // the trainee can tell from the audio alone whether the strike landed on bone, body
        // or limb. These are intentionally short and non-bloody - per the scenario rules.
        public static AudioClip ImpactHead()
        {
            // A dull "thud" with a tiny high-frequency bone ring; emphasises low end.
            return Build("ImpactHead", 0.22f, i =>
                (Sin(95f, T(i)) * 0.55f + Sin(140f, T(i)) * 0.4f + Sin(2200f, T(i)) * 0.18f)
                * Mathf.Exp(-i / 1100f) * 0.7f);
        }

        public static AudioClip ImpactBody()
        {
            // A soft thump - more low-mid body than head. Reads like a closed-fist strike.
            return Build("ImpactBody", 0.18f, i =>
                (Sin(140f, T(i)) * 0.6f + Sin(70f, T(i)) * 0.35f)
                * Mathf.Exp(-i / 900f) * 0.55f);
        }

        public static AudioClip ImpactLimb()
        {
            // A slap/swat - more high frequency and short. Sounds like arm/leg contact.
            return Build("ImpactLimb", 0.12f, i =>
                (Sin(310f, T(i)) * 0.5f + Sin(620f, T(i)) * 0.25f)
                * Mathf.Exp(-i / 700f) * 0.5f);
        }

        public static AudioClip Footstep()
        {
            // Single boot step - leather sole on wood. Used by the walk controller.
            var r = Rng(211);
            return Build("Footstep", 0.18f, i =>
                (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-i / 600f) * 0.45f
                + Sin(120f, T(i)) * Mathf.Exp(-i / 800f) * 0.25f);
        }

        public static AudioClip CuffChain() // metallic jingle when arms swing
        {
            return Build("CuffChain", 0.45f, i =>
                (Sin(880f, T(i)) * Mathf.Exp(-i / 1800f) * 0.18f
                + Sin(1320f, T(i)) * Mathf.Exp(-i / 1500f) * 0.14f
                + Sin(1760f, T(i)) * Mathf.Exp(-i / 1200f) * 0.10f));
        }

        public static AudioClip Drawer()      // wooden drawer sliding
        {
            var r = Rng(151);
            return Build("Drawer", 0.42f, i =>
                (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-i / 1400f) * 0.22f +
                Sin(120f, T(i)) * Mathf.Exp(-i / 2600f) * 0.3f);
        }
    }

    /// <summary>Central audio service: 2D and 3D one-shots plus loops.</summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        void Awake()
        {
            Instance = this;
            Register("Click", ProceduralAudio.Click());
            Register("Beep", ProceduralAudio.Beep());
            Register("Error", ProceduralAudio.Error());
            Register("Success", ProceduralAudio.Success());
            Register("Unlock", ProceduralAudio.Unlock());
            Register("Thunder", ProceduralAudio.Thunder());
            Register("Rain", ProceduralAudio.Rain());
            Register("Crackle", ProceduralAudio.Crackle());
            Register("Chime", ProceduralAudio.Chime());
            Register("Paper", ProceduralAudio.Paper());
            Register("RadioStatic", ProceduralAudio.RadioStatic());
            Register("Knock", ProceduralAudio.Knock());
            Register("Drawer", ProceduralAudio.Drawer());
            // Zone-specific impact sounds for the realistic custody scenario.
            Register("ImpactHead", ProceduralAudio.ImpactHead());
            Register("ImpactBody", ProceduralAudio.ImpactBody());
            Register("ImpactLimb", ProceduralAudio.ImpactLimb());
            Register("Footstep", ProceduralAudio.Footstep());
            Register("CuffChain", ProceduralAudio.CuffChain());
        }

        void Register(string name, AudioClip clip)
        {
            if (clip != null) clips[name] = RuntimeAssets.Own(clip);
        }

        public AudioClip Get(string name)
        {
            AudioClip c;
            return clips.TryGetValue(name, out c) ? c : null;
        }

        /// <summary>Non-spatial (2D) one-shot, e.g. UI feedback and subtitles.</summary>
        public void Play(string name, float vol = 1f, float pitch = 1f)
        {
            AudioClip c = Get(name);
            if (c == null) return;
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.spatialBlend = 0f;
            s.volume = vol;
            s.pitch = pitch;
            s.clip = c;
            s.Play();
            Destroy(s, c.length / Mathf.Max(0.2f, pitch) + 0.15f);
        }

        /// <summary>Spatial (3D) one-shot at a world position.</summary>
        public AudioSource PlayAt(string name, Vector3 pos, float vol = 1f, float maxDist = 8f)
        {
            AudioClip c = Get(name);
            if (c == null) return null;
            GameObject go = new GameObject("SFX_" + name);
            go.transform.position = pos;
            AudioSource s = go.AddComponent<AudioSource>();
            s.spatialBlend = 1f;
            s.volume = vol;
            s.maxDistance = maxDist;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.dopplerLevel = 0f;
            s.clip = c;
            s.Play();
            Destroy(go, c.length + 0.15f);
            return s;
        }

        public AudioSource CreateLoop2D(string name, float vol)
        {
            AudioClip c = Get(name);
            if (c == null) return null;
            GameObject go = new GameObject("Loop_" + name);
            AudioSource s = go.AddComponent<AudioSource>();
            s.clip = c;
            s.loop = true;
            s.volume = vol;
            s.spatialBlend = 0f;
            s.Play();
            return s;
        }

        public AudioSource CreateLoopAt(string name, Vector3 pos, float vol, float maxDist = 6f)
        {
            AudioClip c = Get(name);
            if (c == null) return null;
            GameObject go = new GameObject("Loop_" + name);
            go.transform.position = pos;
            AudioSource s = go.AddComponent<AudioSource>();
            s.clip = c;
            s.loop = true;
            s.volume = vol;
            s.spatialBlend = 1f;
            s.maxDistance = maxDist;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.dopplerLevel = 0f;
            s.Play();
            return s;
        }
    }
}
