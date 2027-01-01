namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Battle for Zendikar.</summary>
static class BattleForZendikarRivals
{
    public static readonly Rival[] All =
    [
        // Everything that gives two mana where one was asked for, and then the end of everything.
        new("Ulamog, the Ceaseless Hunger", "Room for Dessert", "3 Ulamog, the Ceaseless Hunger; 2 Artisan of Kozilek; 1 Void Winnower; 2 Conduit of Ruin; 1 All Is Dust; 3 Kozilek's Channeler; 3 Endless One; 2 Hedron Archive; 2 Thran Dynamo; 3 Worn Powerstone; 4 Eldrazi Temple; 1 Eye of Ugin; 3 Shrine of the Forsaken Gods; 1 Sanctum of Ugin; 2 Ancient Tomb; 1 Temple of the False God; 2 Spawning Bed; 4 Mishra's Factory"),
        // Small vampires who bite first; each bite that lands under her banner makes them all bigger.
        new("Drana, Liberator of Malakir", "Free Malakir, Drinks Included", "3 Drana, Liberator of Malakir; 3 Vampire Lacerator; 3 Kalastria Healer; 3 Carrier Thrall; 2 Bloodghast; 3 Vampire Nighthawk; 2 Captivating Vampire; 2 Bloodbond Vampire; 1 Ruinous Path; 1 Doom Blade; 1 Blighted Fen; 16 Swamp"),
        // Every land that comes down wakes something up, and there are a great many lands.
        new("Omnath, Locus of Rage", "The Land Is Furious", "3 Omnath, Locus of Rage; 3 Jaddi Offshoot; 2 Lotus Cobra; 2 Rampant Growth; 2 Khalni Heart Expedition; 2 Cultivate; 3 Grove Rumbler; 2 Undergrowth Champion; 2 Valakut Predator; 1 Oran-Rief Hydra; 1 Avenger of Zendikar; 4 Evolving Wilds; 3 Cinder Glade; 6 Forest; 4 Mountain"),
        // It plants scions, feeds them to itself, and comes up with the other side's lands.
        new("Oblivion Sower", "Your Fields, My Seeds", "4 Oblivion Sower; 4 Blisterpod; 3 Call the Scions; 3 Void Attendant; 3 Eyeless Watcher; 2 Unnatural Aggression; 2 Brood Monitor; 1 Deathless Behemoth; 1 Eldrazi Devastator; 4 Eldrazi Temple; 13 Forest"),
        // Little drones nibble a library away, card by card, and the big one tidies up what they leave.
        new("Ruin Processor", "Sorting the Rubble", "3 Ruin Processor; 4 Mist Intruder; 4 Benthic Infiltrator; 3 Sludge Crawler; 2 Culling Drone; 2 Ruination Guide; 2 Wasteland Strangler; 2 Murk Strider; 1 Complete Disregard; 3 Sunken Hollow; 7 Island; 7 Swamp"),
    ];
}
