namespace NEXUS.WindowsForms;

internal enum DefenseMode { Campaign, Survival, BossRush, Training }

internal static class NexusModes
{
    public static string Name(DefenseMode mode) => mode switch
    {
        DefenseMode.Survival => "Supervivencia",
        DefenseMode.BossRush => "Asalto de jefes",
        DefenseMode.Training => "Práctica de combate",
        _ => "Defensa dimensional"
    };

    public static int WaveLimit(DefenseMode mode, int tier, bool final) => mode switch
    {
        DefenseMode.Survival => 0,
        DefenseMode.BossRush => 3,
        DefenseMode.Training => 1,
        _ => tier < 3 ? 2 : final ? 4 : 3
    };

    public static int EnemyLevel(DefenseMode mode, int tier, int wave) => mode switch
    {
        DefenseMode.Survival => Math.Min(16, wave + 1),
        DefenseMode.BossRush => 4 + wave * 2,
        DefenseMode.Training => 1,
        _ => NexusBestiary.Level(tier, wave)
    };

    public static int WaveSize(DefenseMode mode, int tier, int wave) => mode switch
    {
        DefenseMode.Survival => Math.Min(22, 7 + wave),
        DefenseMode.BossRush => 4 + wave,
        DefenseMode.Training => 5,
        _ => 4 + tier + wave
    };

    public static Enemy Spawn(DefenseMode mode, int tier, int wave, int index, bool final)
    {
        bool last = index == WaveSize(mode, tier, wave) - 1;
        if (mode == DefenseMode.Training) return Enemy.Drone;
        if (mode == DefenseMode.BossRush && last)
            return wave switch { 1 => Enemy.Golem, 2 => Enemy.Specter, _ => Enemy.Core };
        if (mode == DefenseMode.Survival)
            return NexusBestiary.Spawn(Math.Min(5, 2 + (wave - 1) / 2), wave, index, last && wave % 5 == 0);
        return NexusBestiary.Spawn(tier, wave, index, final && wave == WaveLimit(mode, tier, final) && last);
    }

    public static bool IsCommander(DefenseMode mode, int tier, int wave, int index) =>
        mode == DefenseMode.BossRush && index == WaveSize(mode, tier, wave) - 1;
}
