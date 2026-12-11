namespace NEXUS.WindowsForms;

internal static class NexusSoundtrack
{
    public const int Rate = 22050;
    private const double Tau = Math.PI * 2;
    private static readonly int[] Roots = [45, 41, 48, 43];
    private static readonly int[] Arpeggio = [0, 7, 12, 15, 7, 19, 12, 7];
    private static readonly int[] Bass = [0, 0, 12, 0, 7, 0, 12, 7];

    public static short[] Render(int track)
    {
        double beat = 60.0 / (track switch { 2 => 136, 1 => 108, _ => 90 });
        double duration = beat * 32;
        var samples = new short[(int)Math.Round(duration * Rate)];
        var random = new Random(1807 + track);
        double previousNoise = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double time = (double)i / Rate;
            double beats = time / beat;
            int root = Roots[(int)(beats / 8) % Roots.Length];
            bool minor = root == 45;
            double step = beats * (track == 2 ? 4 : 2);
            double age = (step % 1) * beat / (track == 2 ? 4 : 2);
            int index = (int)step % 8;
            int note = Arpeggio[index] + (index == 3 && !minor ? 1 : 0);
            double pluck = Tone(root + 12 + note, age) * Math.Exp(-age * 12) * Attack(age, .008);
            double bassAge = beats % .5 * beat;
            double bass = Tone(root - 12 + Bass[(int)(beats * 2) % 8], bassAge) *
                Math.Exp(-bassAge * 5) * Attack(bassAge, .014);

            double chordAge = beats % 8 * beat;
            double padEnvelope = Math.Min(1, Math.Min(chordAge, beat * 8 - chordAge) * 4);
            double pad = (Tone(root, chordAge) + Tone(root + (minor ? 3 : 4), chordAge) +
                Tone(root + 7, chordAge)) * padEnvelope / 3;

            double hitAge = beats % (track == 0 ? 2 : 1) * beat;
            double kick = Math.Sin(Tau * (44 * hitAge + 5 * (1 - Math.Exp(-hitAge * 28)))) * Math.Exp(-hitAge * 23);
            double noise = random.NextDouble() * 2 - 1;
            double brightNoise = (noise - previousNoise) * .5;
            previousNoise = noise;
            double hat = brightNoise * Math.Exp(-bassAge * 70);
            double snare = beats % 2 >= 1 ? noise * Math.Exp(-hitAge * 28) : 0;
            double percussion = kick * (track == 2 ? .27 : .16) + hat * .12 + snare * (track == 0 ? 0 : .16);
            double mix = pad * .27 + pluck * (track == 2 ? .21 : .24) + bass * .27 + percussion;
            double edge = Math.Min(1, Math.Min(time, duration - time) / .012);
            samples[i] = (short)Math.Clamp(mix * edge * 30000, -32767, 32767);
        }
        return samples;
    }

    private static double Attack(double age, double time) => Math.Min(1, age / time);

    private static double Tone(int midi, double time)
    {
        double phase = Tau * 440 * Math.Pow(2, (midi - 69) / 12.0) * time;
        return Math.Sin(phase) * .77 + Math.Sin(phase * 2) * .17 + Math.Sin(phase * 3) * .06;
    }
}
