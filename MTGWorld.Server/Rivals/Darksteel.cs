namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Darksteel.</summary>
static class DarksteelRivals
{
    public static readonly Rival[] All =
    [
        // Eleven mana, and everything else here is a way to eleven or a wall to wait behind.
        new("Darksteel Colossus", "Eleven Is a Number", "3 Darksteel Colossus; 1 Sundering Titan; 1 Bosh, Iron Golem; 2 Darksteel Gargoyle; 2 Duplicant; 2 Solemn Simulacrum; 2 Grid Monitor; 2 Metalworker; 3 Steel Wall; 2 Darksteel Ingot; 2 Worn Powerstone; 2 Thran Dynamo; 1 Gilded Lotus; 4 Cloudpost; 3 Darksteel Citadel; 2 Ancient Tomb; 6 Mountain"),
        // Everything is food, and whatever isn't eaten hands on its counters when it goes.
        new("Arcbound Ravager", "Lick the Plate", "4 Arcbound Ravager; 4 Arcbound Worker; 3 Arcbound Stinger; 2 Arcbound Slith; 2 Arcbound Hybrid; 2 Arcbound Crusher; 1 Arcbound Bruiser; 3 Frogmite; 2 Myr Enforcer; 1 Myr Retriever; 1 Bonesplitter; 4 Darksteel Citadel; 1 Great Furnace; 1 Seat of the Synod; 1 Vault of Whispers; 1 Tree of Tales; 1 Ancient Den; 2 Blinkmoth Nexus; 4 Mishra's Factory"),
        // Something always has to be taken apart to keep the rest together; the leftovers are thrown.
        new("Slobad, Goblin Tinkerer", "Some Assembly Required", "3 Slobad, Goblin Tinkerer; 3 Goblin Welder; 2 Krark-Clan Grunt; 1 Krark-Clan Stoker; 2 Spikeshot Goblin; 2 Goblin Replica; 2 Goblin War Wagon; 1 Bosh, Iron Golem; 3 Myr Retriever; 2 Iron Myr; 1 Shrapnel Blast; 2 Electrostatic Bolt; 4 Great Furnace; 2 Darksteel Citadel; 10 Mountain"),
        // What you have will be an artifact, and what is an artifact will be his.
        new("Memnarch", "Everything in Its Place", "3 Memnarch; 3 Vedalken Engineer; 3 Silver Myr; 2 Lumengrid Warden; 2 Neurok Spy; 2 Solemn Simulacrum; 1 Spire Golem; 1 Duplicant; 2 Domineer; 2 Thirst for Knowledge; 1 Echoing Truth; 1 Gilded Lotus; 1 Worn Powerstone; 4 Seat of the Synod; 12 Island"),
        // They put back what you drew, take what you kept, and come up again from under the floor.
        new("Chittering Rats", "You Had That Already", "4 Chittering Rats; 4 Ravenous Rats; 2 Crypt Rats; 2 Phyrexian Rager; 3 Gravedigger; 1 Dross Harvester; 2 Nim Abomination; 2 Echoing Decay; 2 Terror; 1 Consume Spirit; 17 Swamp"),
    ];
}
