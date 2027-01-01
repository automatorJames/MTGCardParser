namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Guildpact.</summary>
static class GuildpactRivals
{
    public static readonly Rival[] All =
    [
        // Every card drawn is a spark, so he draws; Curiosity upon his own brow is the oldest joke in Izzet.
        new("Niv-Mizzet, the Firemind", "Every Thought Burns", "3 Niv-Mizzet, the Firemind; 2 Wall of Air; 2 Wee Dragonauts; 2 Ogre Savant; 2 Steamcore Weird; 1 Tibor and Lumia; 2 Izzet Signet; 1 Howling Mine; 1 Curiosity; 2 Compulsive Research; 2 Electrolyze; 2 Lightning Bolt; 1 Prophetic Bolt; 2 Steam Vents; 2 Izzet Boilerworks; 7 Island; 6 Mountain"),
        // Servants both white and black: they die, they come back as spirits, and three of those buy a death.
        new("Teysa, Orzhov Scion", "Signed, Sealed, Haunted", "3 Teysa, Orzhov Scion; 2 Mourning Thrull; 2 Orzhov Guildmage; 2 Plagued Rusalka; 2 Ravenous Rats; 2 Orzhov Pontiff; 2 Blind Hunter; 2 Belfry Spirit; 1 Ghost Council of Orzhova; 1 Skeletal Vampire; 1 Angel of Despair; 2 Mortify; 1 Pillory of the Sleepless; 2 Godless Shrine; 2 Orzhov Basilica; 7 Swamp; 6 Plains"),
        // Lands first, then larger and larger Gruul, then the largest, who makes the rest larger still.
        new("Borborygmos", "Speak Loudly, Bring a Rock", "3 Borborygmos; 3 Llanowar Elves; 2 Wood Elves; 2 Gruul Guildmage; 3 Burning-Tree Shaman; 1 Bloodscale Prowler; 2 Rumbling Slum; 2 Streetbreaker Wurm; 1 Skarrgan Skybreaker; 1 Ulasht, the Hate Seed; 2 Lightning Bolt; 2 Farseek; 2 Stomping Ground; 2 Gruul Turf; 8 Forest; 4 Mountain"),
        // A little shock, a spell, and the same little shock again.
        new("Gelectrode", "Do Not Touch the Gel", "4 Gelectrode; 3 Razorfin Hunter; 2 Wee Dragonauts; 2 Steamcore Weird; 2 Petrahydrox; 2 Wall of Air; 1 Djinn Illuminatus; 2 Lightning Bolt; 2 Electrolyze; 1 Pyromatics; 1 Opt; 1 Train of Thought; 2 Steam Vents; 2 Izzet Boilerworks; 7 Island; 6 Mountain"),
        // Everything here has six legs or more, or runs as if it had, and most of it is upon you the turn it comes.
        new("Giant Solifuge", "Too Fast to Swat", "4 Giant Solifuge; 2 Thornscape Familiar; 2 Ironshell Beetle; 2 Pincher Beetles; 2 Goliath Beetle; 2 Phantom Nantuko; 1 Killer Bees; 2 Yavimaya Ants; 2 Gruul Scrapper; 1 Stag Beetle; 2 Symbiotic Beast; 2 Lightning Bolt; 2 Stomping Ground; 2 Gruul Turf; 8 Forest; 4 Mountain"),
    ];
}
