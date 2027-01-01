namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Fifth Dawn.</summary>
static class FifthDawnRivals
{
    public static readonly Rival[] All =
    [
        // All the cats of Taj-Nar, and something sharp for each: once he holds a weapon himself, they all strike twice.
        new("Raksha Golden Cub", "Cub Is a Title", "2 Raksha Golden Cub; 2 Savannah Lions; 2 Leonin Skyhunter; 3 Leonin Den-Guard; 2 Skyhunter Cub; 2 Skyhunter Skirmisher; 2 Skyhunter Patrol; 2 Taj-Nar Swordsmith; 2 Leonin Scimitar; 1 Bonesplitter; 2 Roar of the Kha; 1 Auriok Transfixer; 17 Plains"),
        // Whatever costs one or nothing is in a pocket somewhere, and all of it together makes the big machines cheap.
        new("Trinket Mage", "It's in Here Somewhere", "4 Trinket Mage; 2 Arcbound Worker; 2 Neurok Familiar; 2 Lumengrid Sentinel; 1 Vedalken Archmage; 3 Frogmite; 2 Myr Enforcer; 1 Arcbound Crusher; 2 Aether Spellbomb; 1 Skullclamp; 1 Bonesplitter; 1 Steel Wall; 1 Thirst for Knowledge; 12 Island; 4 Seat of the Synod; 1 Darksteel Citadel"),
        // It makes vampires of everybody, so here are those who can bite many at once, or from across the room.
        new("Mephidross Vampire", "Everyone Is Family Here", "3 Mephidross Vampire; 2 Triskelion; 1 Thrashing Wumpus; 2 Crypt Rats; 2 Grimclaw Bats; 2 Chittering Rats; 2 Dross Prowler; 1 Moriok Scavenger; 1 Sengir Vampire; 1 Soul Collector; 2 Leaden Myr; 2 Echoing Decay; 1 Devour in Shadow; 1 Night's Whisper; 17 Swamp"),
        // It eats two lands every morning, in company that doesn't last long either; what's left of it can still be thrown.
        new("Cosmic Larva", "Two Mountains a Day", "4 Cosmic Larva; 1 Crucible of Worlds; 3 Slith Firewalker; 2 Spark Elemental; 2 Ball Lightning; 2 Vulshok Sorcerer; 2 Lesser Gargadon; 1 Lithophage; 2 Magma Jet; 2 Lightning Bolt; 1 Fling; 18 Mountain"),
        // She was there when it happened, and nothing that is gone is gone for good.
        new("Eternal Witness", "I Remember You", "4 Eternal Witness; 2 Llanowar Elves; 2 Viridian Zealot; 2 Wood Elves; 2 Troll Ascetic; 1 Yavimaya Elder; 1 Genesis; 2 Fangren Hunter; 1 Krosan Tusker; 2 Call of the Herd; 1 Pulse of the Tangle; 1 Regrowth; 2 Predator's Strike; 17 Forest"),
    ];
}
