using System;
using System.IO;
using System.Media;

namespace NEXUS.WindowsForms;

// Original ambient synthesizer loop generated locally. No copyrighted audio files needed.
public sealed class NexusMusic : IDisposable
{
    private readonly Dictionary<int, short[]> tracks = new();
    private SoundPlayer? player;
    private int currentTrack = -1;
    private MemoryStream? stream;
    public bool Enabled { get; private set; }
    public int Volume { get; private set; } = 65;

    public void Set(bool enabled, int volume, int track = 0)
    {
        volume = Math.Clamp(volume, 0, 100);
        if (track == currentTrack && Enabled == enabled && Volume == volume &&
            (player != null || !enabled || volume == 0)) return;
        Stop();
        currentTrack = track;
        Enabled = enabled;
        Volume = volume;
        if (!Enabled || Volume == 0) return;
        const int rate = NexusSoundtrack.Rate;
        if (!tracks.TryGetValue(track, out var loop))
        {
            loop = NexusSoundtrack.Render(track);
            tracks.Add(track, loop);
        }
        int samples = loop.Length;
        stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
        {
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + samples * 2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16); writer.Write((short)1); writer.Write((short)1);
            writer.Write(rate); writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(samples * 2);
            foreach (short sample in loop)
                writer.Write((short)(sample * Volume / 100));

        }
        stream.Position = 0;
        player = new SoundPlayer(stream);
        player.Load();
        player.PlayLooping();
    }

    public void Stop()
    {
        player?.Stop();
        player?.Dispose();
        player = null;
        stream?.Dispose();
        stream = null;
    }

    public void Dispose() => Stop();
}
