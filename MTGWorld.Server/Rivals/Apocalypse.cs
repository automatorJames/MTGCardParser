namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Apocalypse.</summary>
static class ApocalypseRivals
{
    public static readonly Rival[] All =
    [
        // Whatever it fights, it grows; whatever it kills, somebody will want to buy.
        new("Spiritmonger", "Spirits by the Pound", "4 Spiritmonger; 3 Ebony Treefolk; 2 Llanowar Dead; 2 Urborg Elf; 2 Birds of Paradise; 2 Penumbra Bobcat; 2 Penumbra Kavu; 1 Penumbra Wurm; 2 Consume Strength; 1 Pernicious Deed; 1 Death Mutation; 1 Strength of Night; 4 Llanowar Wastes; 2 Bayou; 6 Forest; 5 Swamp"),
        // Whatever one says to it, it has only the one answer.
        new("Mystic Snake", "No, Said the Snake", "4 Mystic Snake; 4 Gaea's Skyfolk; 2 Jungle Barrier; 2 River Boa; 2 Penumbra Bobcat; 2 Living Airship; 1 Warping Wurm; 2 Utopia Tree; 2 Temporal Spring; 1 Aether Mutation; 1 Yavimaya's Embrace; 4 Yavimaya Coast; 2 Tropical Island; 6 Forest; 5 Island"),
        // Soldier enough for the Enlistment Officer, goblin enough for the Ringleader; both of them come and fetch him.
        new("Goblin Legionnaire", "The Few, the Proud, the Short", "4 Goblin Legionnaire; 2 Goblin Ringleader; 2 Enlistment Officer; 1 Gerrard Capashen; 2 Goblin Raider; 2 Benalish Trapper; 2 Ardent Soldier; 1 Goblin Matron; 1 Goblin Marshal; 1 Battle Squadron; 2 Goblin Trenches; 1 Squee's Embrace; 1 Orim's Thunder; 1 Coat of Arms; 4 Battlefield Forge; 2 Plateau; 6 Mountain; 5 Plains"),
        // Ghosts and cats, and some that are both; hardly anything here stays dead.
        new("Spectral Lynx", "Nine Lives and Counting", "4 Spectral Lynx; 3 Putrid Warrior; 2 Glittering Lynx; 2 Jamuraan Lion; 1 Urborg Panther; 1 Mischievous Poltergeist; 2 Haunted Angel; 1 Purraj of Urborg; 1 Jhovall Queen; 1 Desolation Angel; 2 Vindicate; 1 Death Grasp; 1 Gerrard's Verdict; 1 Soul Link; 4 Caves of Koilos; 2 Scrubland; 6 Plains; 5 Swamp"),
        // A little life for a card, and again, and again: Phyrexia's bargain, from its smallest machine to its largest.
        new("Phyrexian Rager", "Too Many Hands in the Pot", "4 Phyrexian Rager; 2 Phyrexian Gargantua; 1 Phyrexian Arena; 2 Grave Defiler; 2 Sanguine Guard; 2 Bone Shredder; 1 Phyrexian Scuta; 2 Phyrexian Debaser; 1 Phyrexian Delver; 1 Phyrexian Plaguelord; 1 Rathi Assassin; 2 Vendetta; 1 Dead Ringers; 1 Urborg Uprising; 15 Swamp; 1 Spawning Pool; 1 Volrath's Stronghold"),
    ];
}
