namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Oath of the Gatewatch.</summary>
static class GatewatchRivals
{
    public static readonly Rival[] All =
    [
        // It has a look at your hand first and takes the best of it; the rest of the brood comes in behind.
        new("Thought-Knot Seer", "I See You Had Plans", "4 Thought-Knot Seer; 4 Eldrazi Mimic; 4 Matter Reshaper; 2 Hedron Crawler; 3 Endless One; 2 Blight Herder; 1 Oblivion Sower; 1 Endbringer; 2 Warping Wail; 1 Titan's Presence; 4 Eldrazi Temple; 3 Ruins of Oran-Rief; 1 Sea Gate Wreckage; 3 Mishra's Factory; 2 Ghost Quarter; 2 Blinkmoth Nexus; 1 Dread Statuary"),
        // Five power with haste and trample on the fourth turn, and nobody can afford to aim at it.
        new("Reality Smasher", "Mind the Rubble", "4 Reality Smasher; 2 Thought-Knot Seer; 4 Eldrazi Mimic; 3 Matter Reshaper; 3 Endless One; 2 Kozilek's Pathfinder; 1 Bane of Bala Ged; 2 Mind Stone; 2 Spatial Contortion; 4 Eldrazi Temple; 2 Ancient Tomb; 4 Mutavault; 3 Mishra's Factory; 2 Ruins of Oran-Rief; 2 Crystal Vein"),
        // Ten mana for a hand full of numbers, no two alike: whatever you cast, he has one of those.
        new("Kozilek, the Great Distortion", "He Has Your Number", "3 Kozilek, the Great Distortion; 1 Chronomaton; 2 Spatial Contortion; 1 Warping Wail; 2 Mind Stone; 2 Hedron Crawler; 2 Palladium Myr; 1 Warden of Geometries; 2 Thran Dynamo; 2 Hedron Archive; 2 Kozilek's Channeler; 1 Conduit of Ruin; 1 Deceiver of Form; 1 Ulamog's Crusher; 4 Eldrazi Temple; 4 Shrine of the Forsaken Gods; 4 Cloudpost; 2 Glimmerpost; 1 Sanctum of Ugin; 2 Mirrorpool"),
        // Small monks with quick tempers, and a spell a turn to set them off.
        new("Stormchaser Mage", "Hair Standing on End", "4 Stormchaser Mage; 3 Monastery Swiftspear; 2 Abbot of Keral Keep; 3 Umara Entangler; 2 Jeskai Windscout; 1 Dragon-Style Twins; 2 Lightning Bolt; 2 Fiery Impulse; 1 Roast; 2 Slip Through Space; 1 Expedite; 1 Brute Strength; 4 Steam Vents; 2 Sulfur Falls; 2 Wandering Fumarole; 4 Island; 4 Mountain"),
        // She puts it right only for those who are behind, so everyone here is very good at falling behind.
        new("Linvala, the Preserver", "Losing Is Half the Plan", "4 Linvala, the Preserver; 3 Timely Reinforcements; 2 Lone Missionary; 2 Knight of the White Orchid; 2 Wall of Resurgence; 2 Nyx-Fleece Ram; 2 Makindi Aeronaut; 2 Steppe Glider; 1 Planar Outburst; 1 Retribution of the Meek; 1 Isolation Zone; 1 Immolating Glare; 1 Seraph Sanctuary; 16 Plains"),
    ];
}
