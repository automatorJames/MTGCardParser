namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Zendikar Rising.</summary>
static class ZendikarRisingRivals
{
    public static readonly Rival[] All =
    [
        // Four colors, one land after another, and every one that lands heals it, feeds it or burns somebody.
        new("Omnath, Locus of Creation", "Four Hands, Four Seasons", "4 Omnath, Locus of Creation; 4 Lotus Cobra; 2 Rampant Growth; 2 Growth Spiral; 3 Brushfire Elemental; 2 Uro, Titan of Nature's Wrath; 1 Canopy Baloth; 2 Felidar Retreat; 1 Phylath, World Sculptor; 1 Lightning Helix; 4 Fabled Passage; 2 Evolving Wilds; 2 Stomping Ground; 2 Breeding Pool; 2 Temple Garden; 3 Forest; 1 Mountain; 1 Plains; 1 Island"),
        // One beetle, a sixth land, and then arithmetic does the rest.
        new("Scute Swarm", "Two, Four, Eight, Sixteen", "4 Scute Swarm; 3 Kazandu Nectarpot; 2 Scythe Leopard; 2 Sakura-Tribe Elder; 3 Rampant Growth; 2 Cultivate; 2 Khalni Heart Expedition; 2 Nessian Hornbeetle; 2 Canopy Baloth; 1 Iridescent Hornbeetle; 1 Overrun; 4 Fabled Passage; 3 Evolving Wilds; 9 Forest"),
        // A great deal of shell, nothing at all in the way of a hurry, and one trick that turns seventeen around.
        new("Charix, the Raging Isle", "Do Not Anchor Here", "4 Charix, the Raging Isle; 3 Ruin Crab; 3 Ancient Crab; 2 Fortress Crab; 2 Jwari Scuttler; 2 King Crab; 2 Tetsuko Umezawa, Fugitive; 3 Twisted Image; 2 Twisted Reflection; 1 Slinn Voda, the Rising Deep; 16 Island"),
        // It picks the pockets of the dead: everything that fills the other side's graveyard puts an edge on the knife.
        new("Nighthawk Scavenger", "Finders, Keepers, Biters", "4 Nighthawk Scavenger; 2 Vampire Nighthawk; 3 Thieves' Guild Enforcer; 3 Nimana Skydancer; 2 Nimana Skitter-Sneak; 2 Malakir Blood-Priest; 2 Burglar Rat; 2 Mind Rot; 2 Feed the Swarm; 1 Bloodchief's Thirst; 1 Hagra Constrictor; 16 Swamp"),
        // The herd charges, a land comes down, and the herd charges again.
        new("Moraug, Fury of Akoum", "Again! Again!", "3 Moraug, Fury of Akoum; 2 Akoum Hellhound; 3 Burning-Fist Minotaur; 2 Kragma Butcher; 3 Rageblood Shaman; 2 Ahn-Crop Crasher; 2 Skyclave Geopede; 2 Gorehorn Minotaurs; 2 Fanatic of Mogis; 1 Neheb, the Eternal; 1 Thundering Rebuke; 3 Evolving Wilds; 2 Fabled Passage; 12 Mountain"),
    ];
}
