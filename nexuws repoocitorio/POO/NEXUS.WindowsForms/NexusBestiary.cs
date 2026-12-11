using System.Drawing;

namespace NEXUS.WindowsForms;

internal enum Enemy { Drone, Stalker, Bastion, Raptor, Spore, Larva, Specter, Golem, Core }

internal sealed record EnemyProfile(string Name, Color Accent, float Radius, float Speed, int Armor, int Impact, string Tip)
{
    public int Health(int level) => Armor + (Armor == 1 ? (level - 1) / 5 : (level - 1) / 3);
}

internal static class NexusBestiary
{
    private static readonly EnemyProfile[] Profiles =
    [
        new("Dron", Color.Gold, 25, .173f, 1, 20, "Apunta al centro del monstruo y usa R para recargar."),
        new("Acechador", Color.Chartreuse, 24, .190f, 2, 18, "El Acechador serpentea. Espera a que cambie de dirección."),
        new("Bastión", Color.Cyan, 34, .139f, 2, 29, "El Bastión aguanta más impactos. La Lanza de fotones perfora su coraza."),
        new("Raptor", Color.OrangeRed, 25, .177f, 1, 22, "El Raptor acelera al cruzar la mitad. Elimínalo antes de la embestida."),
        new("Espora", Color.MediumSpringGreen, 30, .137f, 2, 24, "La Espora libera dos larvas. Prueba el Dispersor o mi pulso con Q."),
        new("Larva", Color.YellowGreen, 16, .231f, 1, 11, "Las larvas son rápidas. Dales prioridad cerca del relé."),
        new("Espectro", Color.Violet, 27, .157f, 2, 22, "El Espectro atraviesa los disparos al volverse tenue. Atácalo cuando brille."),
        new("Gólem", Color.SandyBrown, 41, .110f, 4, 34, "El Gólem tiene mucha armadura. Dispara varias veces o usa la Lanza de fotones."),
        new("Núcleo IRIS", Color.HotPink, 51, .105f, 9, 100, "El Núcleo no puede atravesar el relé. Guarda un pulso para frenarlo.")
    ];

    private static readonly Enemy[][] Rosters =
    [
        [Enemy.Drone, Enemy.Drone, Enemy.Bastion, Enemy.Raptor],
        [Enemy.Drone, Enemy.Stalker, Enemy.Raptor, Enemy.Bastion, Enemy.Spore],
        [Enemy.Stalker, Enemy.Spore, Enemy.Bastion, Enemy.Raptor, Enemy.Specter],
        [Enemy.Raptor, Enemy.Bastion, Enemy.Specter, Enemy.Spore, Enemy.Golem],
        [Enemy.Specter, Enemy.Raptor, Enemy.Spore, Enemy.Golem, Enemy.Stalker]
    ];

    public static EnemyProfile Profile(Enemy enemy) => Profiles[(int)enemy];
    public static int Level(int sector, int wave) => sector + wave - 1;

    public static Enemy Spawn(int sector, int wave, int index, bool boss)
    {
        if (boss) return Enemy.Core;
        Enemy[] roster = Rosters[sector - 1];
        return roster[(index + wave - 1) % roster.Length];
    }
}
