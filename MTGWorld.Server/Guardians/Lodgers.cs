namespace MTGWorld.Server;

/// <summary>
/// Those who lodge in the keeps, one to each, by the key the client knows them by (src/world/guardians/lodgers.ts). They are no part of the way to its lord, cheat worse than any
/// of the fourteen, and are beaten once: what there is for it is their trove (<see cref="Dungeons.Trove"/>). A stage's cards are fitted to the sets that are out as a guardian's are.
/// </summary>
static class Lodgers
{
    public static readonly Guardian[] All =
    [
        // White: an owl who takes the sun down. Nobody attacks who can't fly, and all of hers can.
        new("vesper", "Vesper",
            new("Lights Out", "4 Mesa Pegasus; 4 Phantom Monster; 4 Serra Angel; 3 Air Elemental; 2 Mahamoti Djinn; 2 Swords to Plowshares; 1 Wrath of God; 1 Disenchant; 4 Tundra; 8 Plains; 7 Island", new(House: "Moat")),
            new("Not Another Peep", "2 Mesa Falcon; 3 Serendib Efreet; 3 Thunder Spirit; 4 Serra Angel; 2 Air Elemental; 2 Mahamoti Djinn; 4 Swords to Plowshares; 1 Wrath of God; 1 Disenchant; 1 Sol Ring; 4 Tundra; 7 Plains; 6 Island", new(Lands: 1, Cards: 1, Play: ["Ivory Tower"], House: "Moat")),
            new("The Small Hours", "3 Soltari Priest; 3 Welkin Hawk; 2 Cloud Spirit; 4 Serra Angel; 2 Archangel; 2 Waterspout Djinn; 4 Swords to Plowshares; 1 Wrath of God; 1 Disenchant; 1 Sol Ring; 4 Tundra; 7 Plains; 6 Island", new(Lands: 1, Cards: 1, Play: ["Glorious Anthem"], House: "Moat"))),
        // Blue: the arm that wasn't counted, which helps itself.
        new("ninth", "The Ninth Arm",
            new("Motion Carried", "4 Merfolk of the Pearl Trident; 3 Prodigal Sorcerer; 3 Phantom Monster; 3 Air Elemental; 2 Mahamoti Djinn; 2 Control Magic; 1 Steal Artifact; 3 Unsummon; 2 Counterspell; 1 Braingeyser; 16 Island", new(Cards: 2, Play: ["Old Man of the Sea"])),
            new("Any Other Business", "3 Flying Men; 3 Prodigal Sorcerer; 4 Serendib Efreet; 2 Air Elemental; 2 Mahamoti Djinn; 2 Control Magic; 2 Binding Grasp; 2 Counterspell; 1 Force of Will; 1 Braingeyser; 1 Library of Alexandria; 17 Island", new(Cards: 2, Play: ["Old Man of the Sea"])),
            new("One Arm, One Vote", "4 Man-o'-War; 3 Cloud Spirit; 2 Ophidian; 3 Waterspout Djinn; 1 Tradewind Rider; 2 Mahamoti Djinn; 3 Control Magic; 2 Counterspell; 1 Force of Will; 1 Time Warp; 1 Library of Alexandria; 17 Island", new(Lands: 2, Cards: 3, Play: ["Old Man of the Sea"]))),
        // Black: a physician, whose cure is a life for every card.
        new("lint", "Doctor Lint",
            new("Bedside Manner", "4 Black Knight; 3 Drudge Skeletons; 3 Hypnotic Specter; 3 Sengir Vampire; 1 Royal Assassin; 1 Nightmare; 4 Terror; 3 Drain Life; 1 Mind Twist; 1 Sol Ring; 16 Swamp", new(Lands: 1, Play: ["Underworld Dreams"])),
            new("Second Opinion", "4 Black Knight; 3 Order of the Ebon Hand; 3 Hypnotic Specter; 2 Juz\u00e1m Djinn; 2 Sengir Vampire; 1 Royal Assassin; 3 Terror; 2 Dark Banishing; 2 Hymn to Tourach; 1 Drain Life; 1 Sol Ring; 16 Swamp", new(Life: 5, Play: ["Underworld Dreams"])),
            new("Do Not Resuscitate", "3 Dauthi Slayer; 3 Dauthi Horror; 3 Black Knight; 3 Hypnotic Specter; 2 Nekrataal; 2 Sengir Vampire; 1 Royal Assassin; 3 Dark Banishing; 2 Diabolic Edict; 1 Drain Life; 1 Sol Ring; 16 Swamp", new(Play: ["Underworld Dreams", "The Rack"]))),
        // Red: a temper, which waits for nothing.
        new("temper", "The Temper",
            new("I AM NOT SHOUTING", "4 Goblin Balloon Brigade; 4 Ironclaw Orcs; 4 Hurloon Minotaur; 2 Granite Gargoyle; 1 Dragon Whelp; 2 Fire Elemental; 1 Shivan Dragon; 2 Lightning Bolt; 1 Fireball; 19 Mountain", new(Lands: 1, Play: ["Orcish Oriflamme"], House: "Concordant Crossroads")),
            new("NOBODY ASKED YOU", "3 Goblin Hero; 3 Balduvian Barbarians; 2 Ball Lightning; 3 Granite Gargoyle; 2 Dragon Whelp; 2 Balduvian Horde; 2 Shivan Dragon; 4 Lightning Bolt; 2 Incinerate; 1 Fireball; 16 Mountain", new(Lands: 1, Cards: 1, Play: ["Orcish Oriflamme"], House: "Concordant Crossroads")),
            new("AND ANOTHER THING", "3 Jackal Pup; 3 Mogg Fanatic; 3 Ball Lightning; 2 Balduvian Horde; 3 Rathi Dragon; 2 Shivan Dragon; 4 Lightning Bolt; 3 Incinerate; 1 Fireball; 16 Mountain", new(Lands: 1, Cards: 2, Play: ["Orcish Oriflamme"], House: "Concordant Crossroads"))),
        // Green: a beaver minding somebody else's throne.
        new("gnaw", "Regent Gnaw",
            new("By Order of the Regent", "4 Llanowar Elves; 3 Grizzly Bears; 2 Thicket Basilisk; 3 War Mammoth; 3 Craw Wurm; 2 Force of Nature; 3 Ice Storm; 2 Giant Growth; 1 Regrowth; 1 Hurricane; 16 Forest", new(Lands: 2, Cards: 1, Play: ["Wall of Wood"])),
            new("Legs of the Table", "4 Fyndhorn Elves; 3 Spectral Bears; 4 Erhnam Djinn; 2 Deadly Insect; 2 Craw Wurm; 2 Force of Nature; 3 Ice Storm; 1 Thermokarst; 2 Giant Growth; 1 Hurricane; 16 Forest", new(Lands: 2, Cards: 1, Play: ["Wall of Wood"])),
            new("Four Hundred Years Is a Long Time", "4 Llanowar Elves; 4 River Boa; 4 Erhnam Djinn; 3 Trained Armodon; 2 Deadly Insect; 1 Verdant Force; 2 Thermokarst; 1 Overrun; 1 Giant Growth; 18 Forest", new(Lands: 2, Play: ["Wall of Roots", "Gaea's Touch"]))),
        // No color: a cuckoo, and what it keeps in other people's nests.
        new("cuckoo", "Cuckoo",
            new("One O'Clock", "3 Living Wall; 4 Juggernaut; 4 Obsianus Golem; 4 Clockwork Beast; 2 Jade Statue; 1 Mana Vault; 1 Icy Manipulator; 2 Rod of Ruin; 1 Jayemdae Tome; 4 Mishra's Factory; 2 Island; 3 Mountain; 3 Plains; 3 Swamp; 3 Forest", new(Lands: 1, Cards: 3, Life: 8, Play: ["The Hive", "Sol Ring"])),
            new("Still One O'Clock", "3 Yotian Soldier; 4 Juggernaut; 4 Su-Chi; 3 Phyrexian War Beast; 2 Triskelion; 1 Clockwork Beast; 1 Tetravus; 1 Mana Vault; 1 Icy Manipulator; 1 Jayemdae Tome; 4 Mishra's Factory; 3 Island; 3 Mountain; 3 Plains; 3 Swamp; 3 Forest", new(Cards: 3, Life: 6, Play: ["The Hive", "Sol Ring", "Mana Vault"])),
            new("One O'Clock Again", "3 Bottle Gnomes; 3 Yotian Soldier; 4 Juggernaut; 4 Su-Chi; 2 Phyrexian War Beast; 2 Triskelion; 2 Phyrexian Hulk; 1 Tetravus; 1 Icy Manipulator; 4 Mishra's Factory; 3 Island; 3 Mountain; 3 Plains; 3 Swamp; 2 Forest", new(Cards: 3, Life: 6, Play: ["The Hive", "Sol Ring", "Mana Vault"]))),
    ];
}
