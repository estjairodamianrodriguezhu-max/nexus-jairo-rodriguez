using NAudio.Wave;

namespace NEXUS.WindowsForms;

internal sealed class NexusMusic : IDisposable
{
    private sealed class Mixer : ISampleProvider
    {
        private sealed class Voice(short[] samples)
        {
            public short[] Samples { get; } = samples;
            public int Position { get; set; }
        }

        private readonly List<Voice> voices = [];
        private short[]? music;
        private int position;
        private float volume;
        private bool effects = true;
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(NexusSoundtrack.Rate, 1);

        public void SetMusic(short[]? track, float gain)
        {
            lock (voices)
            {
                if (!ReferenceEquals(track, music)) position = 0;
                music = track;
                volume = gain;
            }
        }

        public void SetEffects(bool on)
        {
            lock (voices)
            {
                effects = on;
                if (!on) voices.Clear();
            }
        }

        public void Play(short[] cue)
        {
            lock (voices)
            {
                if (!effects) return;
                if (voices.Count >= 14) voices.RemoveAt(0);
                voices.Add(new Voice(cue));
            }
        }

        public int Read(float[] buffer, int offset, int count)
        {
            lock (voices)
            {
                for (int i = offset; i < offset + count; i++)
                {
                    float sample = 0;
                    if (music != null)
                    {
                        sample = music[position++] * volume;
                        if (position == music.Length) position = 0;
                    }
                    for (int j = voices.Count - 1; j >= 0; j--)
                    {
                        Voice voice = voices[j];
                        sample += voice.Samples[voice.Position++] * (.32f / short.MaxValue);
                        if (voice.Position == voice.Samples.Length) voices.RemoveAt(j);
                    }
                    buffer[i] = Math.Clamp(sample, -.98f, .98f);
                }
            }
            return count;
        }
    }

    private readonly Mixer mixer = new();
    private readonly Dictionary<int, short[]> tracks = [];
    private readonly Dictionary<GameCue, short[]> cues = [];
    private WaveOutEvent? output;
    private bool failed;
    private bool effectsEnabled = true;

    public void Set(bool enabled, int volume, int track = 0, bool remix = false)
    {
        short[]? loop = null;
        if (enabled && volume > 0)
        {
            int key = track * 2 + (remix ? 1 : 0);
            if (!tracks.TryGetValue(key, out loop))
            {
                loop = NexusSoundtrack.Render(track, remix);
                tracks[key] = loop;
            }
            Start();
        }
        mixer.SetMusic(loop, Math.Clamp(volume, 0, 100) * (.0055f / short.MaxValue));
    }

    public void SetEffects(bool enabled)
    {
        effectsEnabled = enabled;
        mixer.SetEffects(enabled);
    }

    public void Play(GameCue cue)
    {
        if (!effectsEnabled) return;
        Start();
        if (failed) return;
        if (!cues.TryGetValue(cue, out short[]? sound))
        {
            sound = NexusSoundtrack.RenderCue(cue);
            cues[cue] = sound;
        }
        mixer.Play(sound);
    }

    private void Start()
    {
        if (failed || output != null) return;
        var device = new WaveOutEvent { DesiredLatency = 75, NumberOfBuffers = 3 };
        try
        {
            device.Init(new NAudio.Wave.SampleProviders.SampleToWaveProvider16(mixer));
            device.Play();
            output = device;
        }
        catch (Exception)
        {
            device.Dispose();
            failed = true;
        }
    }

    public void Dispose()
    {
        output?.Dispose();
        output = null;
    }
}
