namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Kaldheim.</summary>
static class KaldheimRivals
{
    public static readonly Rival[] All =
    [
        // Elves and roots bring in the land until the serpent has room to come up; after that there is a new coil in every upkeep.
        new("Koma, Cosmos Serpent", "Which End Is the World", "3 Koma, Cosmos Serpent; 4 Llanowar Elves; 2 Ilysian Caryatid; 2 Path to the World Tree; 2 Cultivate; 2 Spirit of the Aldergard; 2 Depart the Realm; 3 Berg Strider; 1 Ravenous Lindwurm; 1 Behold the Multiverse; 4 Rimewood Falls; 8 Snow-Covered Forest; 6 Snow-Covered Island"),
        // Dragons who like treasure, those who bring some along, and a berserker who thinks he is one.
        new("Goldspan Dragon", "That Bridge Was Mine Already", "3 Goldspan Dragon; 3 Dragonkin Berserker; 2 Axgard Cavalry; 2 Gadrak, the Crown-Scourge; 2 Leyline Tyrant; 2 Thunderbreak Regent; 2 Rapacious Dragon; 1 Terror of the Peaks; 3 Frost Bite; 2 Demon Bolt; 1 Seize the Spoils; 17 Mountain"),
        // The dwarves of Axgard at their real trade: each one who sets out comes back with a coin, and the coins buy a dragon.
        new("Magda, Brazen Outlaw", "Heigh-Ho, Hands Up", "3 Magda, Brazen Outlaw; 3 Axgard Cavalry; 3 Fearless Liberator; 2 Seven Dwarves; 2 Vault Robber; 3 Breakneck Berserker; 1 Torbran, Thane of Red Fell; 2 Dwarven Reinforcements; 1 Dwarven Hammer; 1 Goldvein Pick; 1 Rapacious Dragon; 2 Demon Bolt; 16 Mountain"),
        // The dead of Karfell are slow and in no hurry, and whoever falls against them is put on ice for later.
        new("Draugr Necromancer", "Best Served Cold", "3 Draugr Necromancer; 3 Priest of the Haunted Edge; 3 Grim Draugr; 2 Deathknell Berserker; 2 Draugr Recruiter; 1 Karfell Kennel-Master; 1 Jarl of the Forsaken; 1 Dread Rider; 1 Hailstorm Valkyrie; 2 Feed the Serpent; 1 Poison the Cup; 1 Draugr's Helm; 1 Raise the Draugr; 1 Skull Raid; 2 Faceless Haven; 15 Snow-Covered Swamp"),
        // Whatever of yours goes to the grave, he eats; his pack sees to it that something does.
        new("Sarulf, Realm Eater", "My, What a Big Everything", "3 Sarulf, Realm Eater; 2 Young Wolf; 2 Ferocious Pup; 2 Witchstalker; 2 Masked Vandal; 3 Sarulf's Packmate; 1 Wicked Wolf; 1 Briarpack Alpha; 1 Nightpack Ambusher; 1 Wolfir Silverheart; 2 Binding the Old Gods; 2 Poison the Cup; 1 Putrefy; 4 Woodland Chasm; 1 Skemfar Elderhall; 7 Forest; 5 Swamp"),
    ];
}
