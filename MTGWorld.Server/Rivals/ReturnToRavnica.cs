namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Return to Ravnica.</summary>
static class ReturnToRavnicaRivals
{
    public static readonly Rival[] All =
    [
        // Every land that goes to the graveyard is mana to him, and every creature that goes there is a meal for the next.
        new("Deathrite Shaman", "Nothing Stays Buried", "4 Deathrite Shaman; 3 Slitherhead; 3 Lotleth Troll; 3 Dreg Mangler; 2 Korozda Guildmage; 2 Deadbridge Goliath; 1 Corpsejack Menace; 1 Jarad, Golgari Lich Lord; 2 Abrupt Decay; 1 Putrefy; 2 Grisly Salvage; 4 Evolving Wilds; 2 Overgrown Tomb; 2 Golgari Guildgate; 4 Swamp; 4 Forest"),
        // First somebody has to bleed, then he comes, and then the largest things there are come for next to nothing.
        new("Rakdos, Lord of Riots", "No Show Without Blood", "3 Rakdos, Lord of Riots; 4 Rakdos Cackler; 3 Rakdos Shred-Freak; 2 Rakdos Guildmage; 3 Hellhole Flailer; 2 Carnival Hellsteed; 1 Desecration Demon; 1 Steel Hellkite; 1 Artisan of Kozilek; 2 Dreadbore; 1 Terminate; 2 Blood Crypt; 2 Dragonskull Summit; 2 Rakdos Guildgate; 6 Swamp; 5 Mountain"),
        // One centaur, then the same centaur again, and a little life for each as it joins the choir.
        new("Trostani, Selesnya's Voice", "Three Voices, One Choir", "3 Trostani, Selesnya's Voice; 2 Avacyn's Pilgrim; 2 Centaur's Herald; 2 Vitu-Ghazi Guildmage; 3 Call of the Conclave; 2 Centaur Healer; 2 Seller of Songbirds; 1 Wayfaring Temple; 1 Phantom General; 1 Growing Ranks; 1 Coursers' Accord; 1 Armada Wurm; 2 Selesnya Charm; 2 Temple Garden; 2 Sunpetal Grove; 2 Selesnya Guildgate; 1 Grove of the Guardian; 5 Forest; 5 Plains"),
        // He is in no hurry: small clerks of the guild bring him cards until he deigns to come down and point at somebody.
        new("Niv-Mizzet, Dracogenius", "I Thought of That First", "3 Niv-Mizzet, Dracogenius; 2 Goblin Electromancer; 2 Nivix Guildmage; 2 Frostburn Weird; 2 Runewing; 2 Stealer of Secrets; 1 Tandem Lookout; 1 Hypersonic Dragon; 1 Ophidian Eye; 2 Think Twice; 2 Izzet Charm; 1 Electrolyze; 2 Izzet Keyrune; 2 Steam Vents; 2 Sulfur Falls; 2 Izzet Guildgate; 6 Island; 5 Mountain"),
        // Any card at all can be one more rat, and each rat makes the others larger; even the land counts as one.
        new("Pack Rat", "And Another, and Another", "4 Pack Rat; 2 Drainpipe Vermin; 3 Typhoid Rats; 3 Ravenous Rats; 1 Rotting Rats; 2 Chittering Rats; 2 Crypt Rats; 1 Pestilence Rats; 1 Marrow-Gnawer; 2 Ultimate Price; 1 Victim of Night; 3 Mutavault; 15 Swamp"),
    ];
}
