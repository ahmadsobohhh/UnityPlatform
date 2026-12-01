using System.Collections.Generic;
using UnityEngine;

namespace ImagineQuest.Gameplay
{
    public enum Sfx { Footstep, Jump, Land, DoorCreak, StoneDoor, Chest, PortalOpen, PortalHum, PortalEnter, Fanfare }

    /// <summary>
    /// Small synthesized sound library so quests get footsteps, jumps and door sounds without
    /// imported audio assets. Clips are generated once per run and shared.
    /// </summary>
    public static class ProceduralSfx
    {
        private const int Rate = 22050;
        private static readonly float[] FanfareNotes = { 523.25f, 659.25f, 783.99f, 1046.5f };
        private static readonly Dictionary<Sfx, AudioClip[]> clips = new Dictionary<Sfx, AudioClip[]>();
        private static int variant;

        public static void Play(AudioSource source, Sfx sfx, float volume = 1f)
        {
            if (source == null) return;
            var set = Get(sfx);
            var clip = set[variant++ % set.Length];
            source.PlayOneShot(clip, volume * DefaultVolume(sfx));
        }

        /// <summary>The shared clip for a sound (e.g. to loop PortalHum on an AudioSource).</summary>
        public static AudioClip Clip(Sfx sfx) => Get(sfx)[0];

        private static float DefaultVolume(Sfx sfx) =>
            sfx == Sfx.Footstep ? .22f : sfx == Sfx.Jump ? .25f : sfx == Sfx.Land ? .3f : sfx == Sfx.Fanfare ? .45f : .5f;

        // Soft square wave (fewer harsh harmonics than a pure square).
        private static float Square(float cycles) => Mathf.Clamp(Mathf.Sin(cycles * 2 * Mathf.PI) * 3f, -1f, 1f);

        private static AudioClip[] Get(Sfx sfx)
        {
            if (clips.TryGetValue(sfx, out var set) && set[0] != null) return set;
            int count = sfx == Sfx.Footstep ? 4 : 1;
            set = new AudioClip[count];
            for (int i = 0; i < count; i++) set[i] = Build(sfx, i);
            clips[sfx] = set;
            return set;
        }

        private static AudioClip Build(Sfx sfx, int seed)
        {
            var random = new System.Random(97 + (int)sfx * 31 + seed);
            float duration = sfx == Sfx.Footstep ? .13f : sfx == Sfx.Jump ? .16f : sfx == Sfx.Land ? .18f :
                sfx == Sfx.DoorCreak ? 1.1f : sfx == Sfx.Chest ? .7f : sfx == Sfx.PortalOpen ? 1.6f :
                sfx == Sfx.PortalHum ? 2f : sfx == Sfx.PortalEnter ? 1.4f : sfx == Sfx.Fanfare ? 2.2f : 1.3f;
            var data = new float[(int)(Rate * duration)];
            float low = 0, phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float p = t / duration;
                float noise = (float)random.NextDouble() * 2 - 1;
                float sample;
                switch (sfx)
                {
                    case Sfx.Footstep:
                        // Muffled thud on stone/wood: low-passed noise with a fast decay.
                        low += (noise - low) * (.16f + seed * .02f);
                        sample = low * Mathf.Exp(-t * 38f) * 2.4f + Mathf.Sin(t * 2 * Mathf.PI * (85 + seed * 9)) * Mathf.Exp(-t * 50f) * .5f;
                        break;
                    case Sfx.Jump:
                        low += (noise - low) * .3f;
                        sample = low * Mathf.Sin(p * Mathf.PI) * .6f;
                        break;
                    case Sfx.Land:
                        low += (noise - low) * .12f;
                        sample = low * Mathf.Exp(-t * 22f) * 3f + Mathf.Sin(t * 2 * Mathf.PI * 62) * Mathf.Exp(-t * 30f) * .7f;
                        break;
                    case Sfx.DoorCreak:
                        // A wobbling, rough tone that slides in pitch like old hinges.
                        float freq = 210 + 90 * Mathf.Sin(p * 5.3f) + 40 * Mathf.Sin(p * 23f);
                        phase += freq / Rate;
                        float saw = (phase % 1f) * 2 - 1;
                        float grain = Mathf.Abs(Mathf.Sin(t * 2 * Mathf.PI * 34)) > .6f ? 1 : .3f;
                        sample = saw * grain * .35f * Mathf.Sin(p * Mathf.PI);
                        break;
                    case Sfx.Chest:
                        phase += (140 + 120 * p) / Rate;
                        low += (noise - low) * .2f;
                        sample = ((phase % 1f) * 2 - 1) * .2f * Mathf.Sin(p * Mathf.PI) + low * Mathf.Exp(-(1 - p) * 30f) * 1.5f;
                        break;
                    case Sfx.PortalOpen:
                    {
                        // Rising shimmer: a sweeping chord over airy noise.
                        float sweep = 180 + 520 * p * p;
                        phase += sweep / Rate;
                        low += (noise - low) * .25f;
                        float shimmer = Mathf.Sin(phase * 2 * Mathf.PI) + .5f * Mathf.Sin(phase * 3 * Mathf.PI) + .3f * Mathf.Sin(phase * 5.04f * Mathf.PI);
                        sample = (shimmer * .22f + low * .5f) * Mathf.Sin(p * Mathf.PI) * (.4f + .6f * p);
                        break;
                    }
                    case Sfx.PortalHum:
                    {
                        // Seamless 2 s loop: whole-cycle frequencies (55 Hz, 82.5 Hz, 0.5 Hz wobble).
                        float wobble = 1 + .3f * Mathf.Sin(2 * Mathf.PI * .5f * t);
                        sample = (Mathf.Sin(2 * Mathf.PI * 55 * t) * .5f + Mathf.Sin(2 * Mathf.PI * 82.5f * t) * .3f +
                                  Mathf.Sin(2 * Mathf.PI * 220 * t) * .08f) * .45f * wobble;
                        break;
                    }
                    case Sfx.PortalEnter:
                    {
                        // A deep whoosh that rushes past.
                        low += (noise - low) * Mathf.Lerp(.04f, .4f, Mathf.Sin(p * Mathf.PI));
                        phase += (90 + 400 * Mathf.Sin(p * Mathf.PI)) / Rate;
                        sample = (low * 2.2f + Mathf.Sin(phase * 2 * Mathf.PI) * .25f) * Mathf.Sin(p * Mathf.PI);
                        break;
                    }
                    case Sfx.Fanfare:
                    {
                        // Four rising notes then a held major chord.
                        int note = Mathf.Min(3, (int)(t / .18f));
                        float local = t - note * .18f;
                        float tone;
                        if (t < .72f)
                            tone = Square(t * FanfareNotes[note]) * Mathf.Exp(-local * 6f);
                        else
                        {
                            float held = t - .72f;
                            tone = (Square(t * 523.25f) + Square(t * 659.25f) + Square(t * 783.99f)) / 3f * Mathf.Exp(-held * 1.4f);
                        }
                        sample = tone * .35f;
                        break;
                    }
                    default: // StoneDoor: a heavy grinding rumble.
                        low += (noise - low) * .05f;
                        sample = (low * 3.2f + Mathf.Sin(t * 2 * Mathf.PI * 48) * .25f) * Mathf.Sin(p * Mathf.PI);
                        break;
                }
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }
            var clip = AudioClip.Create("Sfx " + sfx + " " + seed, data.Length, 1, Rate, false);
            if (sfx == Sfx.PortalHum) clip.name = "Sfx portal hum loop";
            clip.SetData(data, 0);
            return clip;
        }
    }
}
