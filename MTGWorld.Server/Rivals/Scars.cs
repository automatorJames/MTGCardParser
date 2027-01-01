namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Scars of Mirrodin.</summary>
static class ScarsRivals
{
    public static readonly Rival[] All =
    [
        // Machines that come apart into more machines, fed by three very old buildings that only work together.
        new("Wurmcoil Engine", "Cut It in Half and See", "3 Wurmcoil Engine; 3 Palladium Myr; 2 Worn Powerstone; 3 Perilous Myr; 2 Steel Wall; 2 Clone Shell; 2 Precursor Golem; 1 Myr Battlesphere; 2 Triskelion; 1 Su-Chi; 2 Contagion Clasp; 4 Urza's Mine; 4 Urza's Power Plant; 4 Urza's Tower; 3 Glimmerpost; 2 Mishra's Factory"),
        // Every dragon that was ever built and not hatched, and the lands that can pay for the oil.
        new("Steel Hellkite", "Hatched from a Blueprint", "4 Steel Hellkite; 3 Dragon Engine; 1 Clockwork Dragon; 2 Lotus Guardian; 3 Snapsail Glider; 3 Palladium Myr; 2 Mind Stone; 1 Thran Dynamo; 2 Bottle Gnomes; 2 Tumble Magnet; 4 Cloudpost; 4 Glimmerpost; 2 Temple of the False God; 4 Mishra's Factory; 3 Stalking Stones"),
        // Ten drops of poison are enough, and everybody here carries some.
        new("Skithiryx, the Blight Dragon", "Dead but Catching", "3 Skithiryx, the Blight Dragon; 4 Plague Stinger; 3 Ichor Rats; 2 Hand of the Praetors; 2 Contagious Nim; 2 Necropede; 2 Ichorclaw Myr; 1 Blackcleave Goblin; 1 Tainted Strike; 2 Grasp of Darkness; 1 Contagion Clasp; 17 Swamp"),
        // All its relations, none of whom can stay dead, and an urn for each of them in case.
        new("Kuldotha Phoenix", "Three Urns for the Ashes", "4 Kuldotha Phoenix; 2 Shivan Phoenix; 2 Bogardan Phoenix; 1 Shard Phoenix; 2 Molten Firebird; 1 Firestorm Phoenix; 2 Iron Myr; 2 Perilous Myr; 3 Golden Urn; 2 Panic Spellbomb; 2 Kuldotha Rebirth; 13 Mountain; 4 Great Furnace"),
        // He can mend any elf but himself, so the others stand in front; with mana to spare, they all charge.
        new("Ezuri, Renegade Leader", "Any Elf but Me", "3 Ezuri, Renegade Leader; 4 Llanowar Elves; 2 Arbor Elf; 2 Copperhorn Scout; 2 Ezuri's Archers; 2 Elvish Visionary; 2 Wren's Run Vanquisher; 1 Viridian Zealot; 2 Imperious Perfect; 1 Jagged-Scar Archers; 1 Ezuri's Brigade; 1 Lys Alana Huntmaster; 17 Forest"),
    ];
}
