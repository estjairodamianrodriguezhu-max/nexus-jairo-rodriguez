namespace NEXUS.WindowsForms;

internal enum GameCue
{
    Step, Splash, Boost, Scan, Cut, Lock, Recovery, Portal, Wave, Mission, Fail, Reload, Hit, Break,
    Pulse, Heal, Plasma, Ion, Photon, Repeater, Cryo, Arc
}

internal static class NexusSoundtrack
{
    public const int Rate = 22050;
    private const double Tau = Math.PI * 2;
    private static readonly int[] Roots = [45, 41, 48, 43];
    private static readonly int[] Arpeggio = [0, 7, 12, 15, 7, 19, 12, 7];
    private static readonly int[] Bass = [0, 0, 12, 0, 7, 0, 12, 7];

    public static short[] Render(int track, bool remix = false)
    {
        bool urgent = track is 2 or 3 or 4;
        double beat = 60.0 / (track switch { 1 => 112, 2 => 136, 3 => 150, 4 => 128, 5 => 100, _ => 96 });
        if (remix) beat *= .91;
        double duration = beat * 32;
        var samples = new short[(int)Math.Round(duration * Rate)];
        var random = new Random(1807 + track);
        double previousNoise = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double time = (double)i / Rate;
            double beats = time / beat;
            int chord = (int)(beats / 8) % Roots.Length;
            int root = Roots[(chord + track) % Roots.Length] + (track == 4 ? -5 : 0);
            bool minor = Roots[(chord + track) % Roots.Length] == 45;
            double step = beats * (urgent || remix ? 4 : 2);
            double age = (step % 1) * beat / (urgent || remix ? 4 : 2);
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

            double hitAge = beats % (!urgent && !remix && track == 0 ? 2 : 1) * beat;
            double kick = Math.Sin(Tau * (44 * hitAge + 5 * (1 - Math.Exp(-hitAge * 28)))) * Math.Exp(-hitAge * 23);
            double noise = random.NextDouble() * 2 - 1;
            double brightNoise = (noise - previousNoise) * .5;
            previousNoise = noise;
            double hat = brightNoise * Math.Exp(-bassAge * 70);
            double snare = beats % 2 >= 1 ? noise * Math.Exp(-hitAge * 28) : 0;
            double drumFill = beats % 8 > 7.25 ? brightNoise * Math.Exp(-(beats % .125) * beat * 70) * .16 : 0;
            double percussion = kick * (urgent ? .32 : .23) + hat * .12 + snare * .16 + drumFill;
            double gatedPad = pad * (urgent || remix ? .45 + .55 * Math.Min(1, hitAge * 6) : 1);
            double mix = gatedPad * .29 + pluck * .23 + bass * .29 + percussion;
            if (track == 3 || remix)
                mix += Tone(root + 19, (beats % .25) * beat) * Math.Exp(-(beats % .25) * 8) * .10;
            double edge = Math.Min(1, Math.Min(time, duration - time) / .012);
            samples[i] = (short)Math.Clamp(mix * edge * 30000, -32767, 32767);
        }
        return samples;
    }

    public static short[] RenderCue(GameCue cue)
    {
        var (length, frequency, glide, noise, harmonics) = cue switch
        {
            GameCue.Step => (.11, 78.0, -360.0, .44, .08),
            GameCue.Splash => (.23, 170.0, -440.0, .59, .05),
            GameCue.Boost => (.28, 185.0, 900.0, .60, .35),
            GameCue.Scan => (.19, 550.0, 860.0, .04, .13),
            GameCue.Cut => (.25, 213.0, -90.0, .48, .71),
            GameCue.Lock => (.24, 430.0, 1260.0, .03, .24),
            GameCue.Recovery => (.37, 392.0, 570.0, .05, .32),
            GameCue.Portal => (.70, 117.0, 420.0, .18, .49),
            GameCue.Wave => (.52, 141.0, 300.0, .08, .46),
            GameCue.Mission => (.72, 329.0, 325.0, .02, .56),
            GameCue.Fail => (.59, 260.0, -290.0, .11, .41),
            GameCue.Reload => (.17, 490.0, -710.0, .48, .46),
            GameCue.Hit => (.095, 102.0, -280.0, .45, .08),
            GameCue.Break => (.24, 88.0, -165.0, .70, .30),
            GameCue.Pulse => (.44, 210.0, -290.0, .21, .45),
            GameCue.Heal => (.39, 433.0, 370.0, .03, .37),
            GameCue.Ion => (.24, 73.0, -105.0, .76, .35),
            GameCue.Photon => (.26, 650.0, -1590.0, .32, .60),
            GameCue.Repeater => (.065, 445.0, -1150.0, .31, .31),
            GameCue.Cryo => (.26, 1140.0, -1900.0, .24, .60),
            GameCue.Arc => (.28, 127.0, 890.0, .58, .75),
            _ => (.15, 349.0, -1610.0, .29, .34)
        };
        var samples = new short[(int)(length * Rate)];
        var random = new Random(337 + (int)cue);
        for (int i = 0; i < samples.Length; i++)
        {
            double time = (double)i / Rate;
            double normalized = time / length;
            double phase = Tau * (frequency * time + glide * time * time * .5);
            double envelope = Attack(time, .004) * Math.Pow(1 - normalized, cue == GameCue.Mission ? 1.8 : 3.0);
            double tone = Math.Sin(phase) * (1 - noise * .65)
                + harmonics * Math.Sin(phase * (cue == GameCue.Arc ? 3.83 : 1.498));
            double crackle = (random.NextDouble() * 2 - 1) * noise;
            samples[i] = (short)Math.Clamp((tone + crackle) * envelope * 21300, -32767, 32767);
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
