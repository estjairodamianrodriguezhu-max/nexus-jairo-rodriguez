using System.Drawing;

namespace NEXUS.WindowsForms;

internal sealed record NexusRegion(string Code, string Name, string Brief, Color Ground, Color Detail, Color Water)
{
    public string Title => $"{Code}  /  {Name}";
}

internal enum AmmoType { Plasma, Ion, Photon, Pulse, Cryo, Arc }

internal sealed record NexusWeapon(string Name, string Description, int Magazine, int Damage,
    double Cooldown, double Reload, float Spread, int Cost, Color Beam, AmmoType Ammo, int Reserve);

internal static class NexusCampaign
{
    public static readonly NexusRegion[] Regions =
    [
        new("IRIS-07", "Valle de Cristal", "Ríos minerales y bosques de roca.", Color.FromArgb(56, 78, 61), Color.OliveDrab, Color.FromArgb(19, 73, 88)),
        new("IRIS-12", "Sector Abisal", "Canales profundos y depósitos sumergidos.", Color.FromArgb(50, 61, 77), Color.SlateGray, Color.FromArgb(22, 43, 84)),
        new("IRIS-19", "Bosque de Bruma", "Islas entre humedales. Los acechadores serpentean al atacar.", Color.FromArgb(52, 78, 54), Color.DarkSeaGreen, Color.FromArgb(28, 68, 58)),
        new("IRIS-26", "Caldera Roja", "Surcos de lava y rutas sobre basalto. Los bastiones resisten varios impactos.", Color.FromArgb(74, 52, 46), Color.Sienna, Color.FromArgb(138, 44, 22)),
        new("IRIS-31", "Glaciar del Umbral", "Cruza las grietas de hielo hasta la defensa final.", Color.FromArgb(106, 133, 143), Color.LightSteelBlue, Color.FromArgb(29, 65, 95))
    ];

    public static readonly NexusWeapon[] Weapons =
    [
        new("Carabina de plasma", "Cadencia equilibrada y blanco individual.", 16, 1, .16, .72, 5, 0, Color.Aqua, AmmoType.Plasma, 144),
        new("Dispersor iónico", "El pulso amplio alcanza varios enemigos juntos.", 12, 1, .38, .94, 48, 6, Color.Orange, AmmoType.Ion, 84),
        new("Lanza de fotones", "Impacto doble para romper blindaje.", 9, 3, .43, 1.05, 3, 9, Color.Orchid, AmmoType.Photon, 63),
        new("Aguja de pulsos", "Cargador grande y fuego continuo al mantener clic.", 28, 1, .085, .96, 1, 12, Color.LightGreen, AmmoType.Pulse, 224),
        new("Inyector criogénico", "Cápsulas de escarcha que ralentizan al objetivo.", 14, 1, .26, .84, 10, 8, Color.LightSkyBlue, AmmoType.Cryo, 112),
        new("Bobina de arco", "Celdas eléctricas que encadenan daño a dos objetivos cercanos al impacto.", 10, 2, .37, 1.0, 8, 11, Color.Yellow, AmmoType.Arc, 70)
    ];

    public static int MissionGoal(int world) => world < 2 ? 1 : world == 4 ? 3 : 2;

    public static int Cleared(NexusSave save, int world) =>
        save.ResolvedRisks.Count(id => id.StartsWith(world + ":", StringComparison.Ordinal));

    public static bool IsOpen(NexusSave save, int world) => world < 2 ||
        (world == 2 ? Cleared(save, 0) + Cleared(save, 1) >= 1 :
            IsOpen(save, world - 1) && Cleared(save, world - 1) >= MissionGoal(world - 1));
}
