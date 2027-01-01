namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Modern Horizons.</summary>
static class HorizonsRivals
{
    public static readonly Rival[] All =
    [
        // Nobody pays for it: the small dead carry it up, and those already buried are the rest of the price.
        new("Hogaak, Arisen Necropolis", "No Mana Was Spent", "3 Hogaak, Arisen Necropolis; 4 Stitcher's Supplier; 3 Satyr Wayfinder; 3 Carrion Feeder; 3 Gravecrawler; 3 Bloodghast; 2 Vengevine; 1 Golgari Grave-Troll; 2 Assassin's Trophy; 4 Overgrown Tomb; 4 Woodland Cemetery; 1 Nurturing Peatland; 5 Swamp; 2 Forest"),
        // Patients who get up again after every operation, and a doctor who learns something from each.
        new("Yawgmoth, Thran Physician", "This Won't Hurt Me a Bit", "3 Yawgmoth, Thran Physician; 4 Geralf's Messenger; 3 Butcher Ghoul; 3 Putrid Goblin; 3 Bloodghast; 2 Blood Artist; 2 Undead Augur; 1 Gray Merchant of Asphodel; 2 Fatal Push; 17 Swamp"),
        // Every trinket is a mana, and every trinket makes the big machine bigger. His brother's bauble is in there too.
        new("Urza, Lord High Artificer", "Older Brother Knows Best", "3 Urza, Lord High Artificer; 4 Ornithopter; 3 Etherium Sculptor; 2 Master of Etherium; 2 Sai, Master Thopterist; 3 Frogmite; 2 Myr Enforcer; 2 Whirler Rogue; 1 Mishra's Bauble; 2 Mind Stone; 2 Thoughtcast; 4 Seat of the Synod; 2 Darksteel Citadel; 8 Island"),
        // All of them are every kind of creature, so whichever kind is named, it is theirs.
        new("Morophon, the Boundless", "All of the Above", "2 Morophon, the Boundless; 4 Universal Automaton; 4 Woodland Changeling; 2 Taurean Mauler; 2 Avian Changeling; 1 Mirror Entity; 2 Chameleon Colossus; 2 Game-Trail Changeling; 2 Webweaver Changeling; 2 Pillar of Origins; 4 Unclaimed Territory; 4 Vivid Grove; 1 Vivid Crag; 1 Vivid Meadow; 7 Forest"),
        // What the hand throws away comes back as small fires, and some of it as larger ones.
        new("Seasoned Pyromancer", "Burned That Bridge Already", "4 Seasoned Pyromancer; 3 Young Pyromancer; 3 Faithless Looting; 2 Lightning Bolt; 2 Arclight Phoenix; 2 Flamewake Phoenix; 3 Bloodrage Brawler; 2 Goblin Instigator; 1 Rekindling Phoenix; 1 Lava Dart; 17 Mountain"),
    ];
}
