namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Zendikar.</summary>
static class ZendikarRivals
{
    public static readonly Rival[] All =
    [
        // Every land is a flower that opens for her, some of them twice, and the baloths come to the smell.
        new("Lotus Cobra", "It Blooms If You Hold Still", "4 Lotus Cobra; 2 Scute Mob; 2 Nissa's Chosen; 2 Grazing Gladehart; 1 Turntimber Basilisk; 2 Oracle of Mul Daya; 2 Territorial Baloth; 3 Rampaging Baloths; 1 Terra Stomper; 1 Cobra Trap; 2 Harrow; 1 Khalni Heart Expedition; 13 Forest; 4 Terramorphic Expanse"),
        // The whole party is over the hill before anyone has looked at the map. There is one map.
        new("Goblin Guide", "Shortcut, Trust Me", "4 Goblin Guide; 3 Goblin Bushwhacker; 3 Warren Instigator; 3 Goblin Shortcutter; 2 Goblin Ruinblaster; 2 Torch Slinger; 2 Plated Geopede; 1 Expedition Map; 1 Blazing Torch; 3 Burst Lightning; 14 Mountain; 2 Teetering Peaks"),
        // The houses of Malakir by night: small bites first, then the family.
        new("Vampire Nighthawk", "Supper at the Eclipse", "4 Vampire Nighthawk; 2 Vampire Lacerator; 2 Guul Draz Vampire; 2 Gatekeeper of Malakir; 2 Bloodghast; 2 Vampire Hexmage; 1 Blood Seeker; 2 Malakir Bloodwitch; 1 Kalitas, Bloodchief of Ghet; 2 Disfigure; 1 Hideous End; 1 Feast of Blood; 1 Vampire's Bite; 17 Swamp"),
        // A bird for every land, and those who bring more land, or more birds.
        new("Emeria Angel", "Mind the Birds", "4 Emeria Angel; 2 Steppe Lynx; 2 Suntail Hawk; 3 Kor Skyfisher; 2 Kor Aeronaut; 1 Soulcatcher; 2 Kor Cartographer; 1 Shepherd of the Lost; 1 Battle Screech; 1 Sunspring Expedition; 2 Journey to Nowhere; 1 Windborne Charge; 14 Plains; 3 Terramorphic Expanse; 1 Emeria, the Sky Ruin"),
        // Eight arms, eight mana, and eight more for the tide: until then there are hatchlings to hide behind.
        new("Lorthos, the Tidemaker", "Eight of Everything", "3 Lorthos, the Tidemaker; 4 Kraken Hatchling; 2 Windrider Eel; 2 Gomazoa; 2 Merfolk Wayfinder; 2 Sky Ruin Drake; 2 Shoal Serpent; 1 Deep-Sea Kraken; 1 Tidal Kraken; 2 Into the Roil; 1 Mind Stone; 18 Island"),
    ];
}
