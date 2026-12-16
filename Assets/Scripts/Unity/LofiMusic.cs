// RAILINE müziği ve sakin oyun ses efektleri.
// Lo-fi altyapısı OnAudioFilterRead ile üretilir; efektler müzikten bağımsız ses seviyesinde mikslenir.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Railine
{
    [RequireComponent(typeof(AudioSource))]
    public class LofiMusic : MonoBehaviour
    {
        public volatile bool Muted;

        class Voice
        {
            public double f, start, dur, vol, at;
            public int type;
            public double phase;
            public bool sfx;
        }

        readonly List<Voice> voices = new List<Voice>();
        readonly object lk = new object();
        static readonly int[][] CH =
        {
            new[] { 48, 55, 59, 64 }, new[] { 45, 55, 60, 64 },
            new[] { 41, 57, 60, 64 }, new[] { 43, 55, 59, 62 }
        };
        static readonly int[] PN = { 72, 74, 76, 79, 81, 84 };

        double sr = 48000, t, nx = .1;
        int bar;
        System.Random rnd = new System.Random();
        float lp;
        float[] dl;
        int dp;
        float master = .3f, mg, sfxMaster = .22f, sfxGain;

        static double Mf(int m) { return 440 * Math.Pow(2, (m - 69) / 12.0); }

        void Awake()
        {
            sr = AudioSettings.outputSampleRate;
            dl = new float[(int)(sr * .45)];
            var src = GetComponent<AudioSource>();
            // Sessiz döngü klibi: OnAudioFilterRead'in çalışması için kaynak çalmalı.
            var clip = AudioClip.Create("railine_silence", 4096, 1, (int)sr, false);
            clip.SetData(new float[4096], 0);
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = true;
            src.spatialBlend = 0;
            src.volume = 1f;
            src.Play();
        }

        void Note(int m, double at, double dur, int type, double vol, double atk)
        {
            lock (lk)
                voices.Add(new Voice { f = Mf(m), start = at, dur = dur, vol = vol, at = atk, type = type });
        }

        void AddSfx(int[] notes, double spacing, double duration, double volume, double attack)
        {
            if (notes == null || notes.Length == 0) return;
            lock (lk)
            {
                double start = t;
                for (int i = 0; i < notes.Length; i++)
                {
                    voices.Add(new Voice
                    {
                        f = Mf(notes[i]),
                        start = start + i * spacing,
                        dur = duration,
                        vol = volume,
                        at = attack,
                        type = 0,
                        sfx = true
                    });
                }
            }
        }

        // Hafif, kısa ve müziğin akor dünyasına yakın efektler.
        public void PlayUiTick() { AddSfx(new[] { 79, 83 }, .035, .09, .025, .008); }
        public void PlayRailStart() { AddSfx(new[] { 55, 60, 64 }, .095, .25, .045, .015); }
        public void PlayRailComplete() { AddSfx(new[] { 67, 72, 76, 79 }, .085, .32, .055, .018); }
        public void PlayUnlockChime() { AddSfx(new[] { 64, 67, 72, 76 }, .09, .30, .042, .016); }
        public void PlayTrainDepart() { AddSfx(new[] { 48, 55, 60 }, .10, .22, .026, .025); }
        public void PlayTrainArrive() { AddSfx(new[] { 60, 64, 67 }, .075, .20, .028, .012); }
        public void PlayPurchaseChime() { AddSfx(new[] { 60, 67, 72 }, .075, .25, .038, .012); }

        void Schedule()
        {
            while (nx < t + 2)
            {
                var c = CH[bar++ % 4];
                foreach (int m in c) Note(m, nx, 4.6, 1, .07, 1.2);
                Note(c[0] - 12, nx, 2, 0, .12, .05);
                for (int i = 0; i < 8; i++)
                    if (rnd.NextDouble() < .55)
                        Note(PN[rnd.Next(6)], nx + i * .525, 1.4, 0, .06, .01);
                nx += 4.2;
            }
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            Schedule();
            float lpA = (float)(1 - Math.Exp(-2 * Math.PI * 1300 / sr));
            int frames = data.Length / channels;

            for (int n = 0; n < frames; n++)
            {
                double musicSample = 0;
                double effectSample = 0;

                lock (lk)
                {
                    for (int v = voices.Count - 1; v >= 0; v--)
                    {
                        var o = voices[v];
                        double age = t - o.start;
                        if (age < 0) continue;
                        if (age > o.dur + .1)
                        {
                            voices.RemoveAt(v);
                            continue;
                        }

                        double env = age < o.at
                            ? o.vol * age / Math.Max(.001, o.at)
                            : o.vol * Math.Pow(.0001 / o.vol,
                                (age - o.at) / Math.Max(1e-3, o.dur - o.at));

                        o.phase += o.f / sr;
                        if (o.phase >= 1) o.phase -= 1;
                        double wave = o.type == 0
                            ? Math.Sin(2 * Math.PI * o.phase)
                            : (4 * Math.Abs(o.phase - .5) - 1);

                        if (o.sfx) effectSample += wave * env;
                        else musicSample += wave * env;
                    }
                }

                // Lo-fi filtre ve delay yalnızca müzik katmanında kalır.
                lp += lpA * ((float)musicSample - lp);
                float delayed = dl[dp];
                float musicOut = lp + delayed;
                dl[dp] = lp + delayed * .4f;
                dp = (dp + 1) % dl.Length;

                mg += ((Muted ? 0f : master) - mg) * .0005f;
                sfxGain += (sfxMaster - sfxGain) * .0025f;

                float output = musicOut * mg + (float)effectSample * sfxGain;
                for (int c = 0; c < channels; c++)
                    data[n * channels + c] += output;

                t += 1.0 / sr;
            }
        }
    }
}