namespace MTGWorld.Server;

/// <summary>The lords of the six keeps: one for each color, and one in the Quiet Engine.</summary>
static class KeepsGuardians
{
    public static readonly Guardian[] All =
    [
        new("reveille", "Marshal Reveille",
            new("First Light", "3 Savannah Lions; 4 White Knight; 2 Mesa Pegasus; 2 Osai Vultures; 3 Thunder Spirit; 3 Serra Angel; 2 Crusade; 3 Swords to Plowshares; 1 Disenchant; 1 Karakas; 16 Plains", new(Lands: 1)),
            new("The Sun Owes Me", "2 Icatian Javelineers; 3 Order of the White Shield; 2 Order of Leitbur; 2 Mesa Falcon; 2 Wild Aesthir; 2 Thunder Spirit; 1 Blinking Spirit; 3 Serra Angel; 1 Ivory Gargoyle; 3 Swords to Plowshares; 1 Exile; 1 Disenchant; 2 Kjeldoran Outpost; 1 Karakas; 14 Plains", new(Lands: 1, House: "Serra Aviary")),
            new("Cock of the Walk", "2 Soltari Priest; 1 Soltari Monk; 2 White Knight; 3 Welkin Hawk; 2 Mesa Falcon; 2 Benalish Hero; 1 Paladin en-Vec; 3 Cloudchaser Eagle; 2 Serra Angel; 1 Archangel; 1 Empyrial Armor; 3 Swords to Plowshares; 17 Plains", new(Lands: 1, Life: -10, House: "Crusade"))),
        new("quorum", "Madam Quorum",
            new("Point of Order", "3 Flying Men; 3 Prodigal Sorcerer; 3 Serendib Efreet; 1 Old Man of the Sea; 2 Phantom Monster; 1 Azure Drake; 2 Mahamoti Djinn; 2 Control Magic; 2 Boomerang; 2 Counterspell; 1 Braingeyser; 1 Psionic Blast; 17 Island", new(Cards: 1, Life: -5)),
            new("Minutes of the Last Meeting", "3 Storm Crow; 2 Prodigal Sorcerer; 3 Serendib Efreet; 2 Krovikan Sorcerer; 2 Air Elemental; 2 Mahamoti Djinn; 2 Binding Grasp; 1 Control Magic; 2 Counterspell; 1 Force of Will; 2 Lat-Nam's Legacy; 1 Braingeyser; 1 Library of Alexandria; 16 Island", new(Cards: 2)),
            new("Eight Against One", "3 Man-o'-War; 2 Cloud Spirit; 2 Thalakos Seer; 2 Ophidian; 2 Merfolk Looter; 2 Waterspout Djinn; 1 Air Elemental; 1 Killer Whale; 1 Tradewind Rider; 1 Mahamoti Djinn; 2 Counterspell; 2 Control Magic; 1 Whispers of the Muse; 1 Time Warp; 1 Library of Alexandria; 1 Stalking Stones; 15 Island", new(Cards: 2, Play: ["Propaganda"]))),
        new("ossric", "King Ossric the Hale",
            new("Never Better", "4 Black Knight; 2 Drudge Skeletons; 3 Hypnotic Specter; 1 Royal Assassin; 2 Juzám Djinn; 1 Carrion Ants; 3 Sengir Vampire; 1 Nightmare; 1 Bad Moon; 3 Terror; 2 Drain Life; 17 Swamp", new(Life: 4)),
            new("Color in His Cheeks", "3 Knight of Stromgald; 3 Order of the Ebon Hand; 2 Phyrexian War Beast; 1 Hypnotic Specter; 2 Abyssal Specter; 1 Juzám Djinn; 2 Sengir Vampire; 1 Ihsan's Shade; 1 Baron Sengir; 3 Dark Banishing; 2 Hymn to Tourach; 1 Drain Life; 1 Contagion; 17 Swamp", new(Life: 7, Play: ["Drudge Skeletons"])),
            new("A Touch of the Weather", "2 Carnophage; 3 Dauthi Slayer; 2 Dauthi Horror; 3 Knight of Stromgald; 2 Hypnotic Specter; 2 Nekrataal; 1 Juzám Djinn; 1 Gravedigger; 2 Sengir Vampire; 2 Diabolic Edict; 2 Dark Banishing; 1 Drain Life; 1 Volrath's Stronghold; 16 Swamp", new(Life: 0, House: "Bad Moon"))),
        new("simmer", "Grand Duchess Simmer",
            new("Counting to Ten", "3 Granite Gargoyle; 3 Dragon Whelp; 2 Hurloon Minotaur; 1 Two-Headed Giant of Foriys; 1 Crimson Manticore; 1 Fire Elemental; 2 Shivan Dragon; 4 Lightning Bolt; 2 Chain Lightning; 2 Fireball; 1 Disintegrate; 1 Earthquake; 17 Mountain", new(Lands: 1, Life: -5)),
            new("Ten, Already?", "2 Balduvian Barbarians; 2 Brothers of Fire; 2 Storm Shaman; 1 Ball Lightning; 2 Balduvian Horde; 2 Dragon Whelp; 2 Shivan Dragon; 4 Lightning Bolt; 3 Incinerate; 2 Fireball; 1 Lava Burst; 17 Mountain", new(Lands: 1, House: "Mana Flare")),
            new("Deep Breaths", "3 Jackal Pup; 3 Mogg Fanatic; 2 Ball Lightning; 2 Suq'Ata Lancer; 2 Viashino Sandstalker; 2 Rathi Dragon; 1 Volcanic Dragon; 1 Shivan Dragon; 4 Lightning Bolt; 3 Incinerate; 1 Hammer of Bogardan; 16 Mountain", new(Lands: 1, Life: -7, House: "Furnace of Rath"))),
        new("quercus", "Quercus the Eventual",
            new("Not Yet", "4 Llanowar Elves; 2 Wild Growth; 2 Grizzly Bears; 2 Argothian Pixies; 2 Whirling Dervish; 3 Erhnam Djinn; 1 Rabid Wombat; 2 Craw Wurm; 2 Force of Nature; 2 Giant Growth; 1 Hurricane; 1 Pendelhaven; 16 Forest", new(Play: ["Wall of Wood"])),
            new("Give It Time", "4 Fyndhorn Elves; 2 Thallid; 2 Spectral Bears; 2 Nature's Lore; 3 Erhnam Djinn; 1 Yavimaya Ants; 1 Kaysa; 1 Autumn Willow; 2 Deadly Insect; 1 Johtull Wurm; 2 Scaled Wurm; 2 Giant Growth; 1 Pendelhaven; 16 Forest", new(Lands: 1, Play: ["Wall of Wood"])),
            new("The Long Game", "4 Llanowar Elves; 1 Wall of Blossoms; 1 Rampant Growth; 4 River Boa; 3 Trained Armodon; 1 Spike Feeder; 1 Uktabi Orangutan; 4 Erhnam Djinn; 1 Rootbreaker Wurm; 2 Verdant Force; 2 Overrun; 16 Forest", new(Lands: 1, Cards: 1, Life: 5, Play: ["Wall of Roots"], House: "Eladamri's Vineyard"))),
        new("rexTacet", "Rex Tacet",
            new("Three Turns Left", "1 Sol Ring; 2 Basalt Monolith; 3 Yotian Soldier; 1 Dragon Engine; 4 Juggernaut; 4 Su-Chi; 1 Clockwork Avian; 2 Clockwork Beast; 1 Obsianus Golem; 1 Triskelion; 1 Colossus of Sardia; 1 Icy Manipulator; 1 Jayemdae Tome; 4 Urza's Mine; 4 Urza's Power Plant; 4 Urza's Tower; 4 Mishra's Factory; 1 Strip Mine", new(Life: -4, Play: ["Mishra's Factory"])),
            new("Mind the Spring", "1 Sol Ring; 1 Fellwar Stone; 2 Yotian Soldier; 2 Aeolipile; 4 Phyrexian War Beast; 3 Juggernaut; 4 Su-Chi; 1 Clockwork Steed; 1 Clockwork Beast; 1 Adarkar Sentinel; 2 Triskelion; 1 Icy Manipulator; 4 Urza's Mine; 4 Urza's Power Plant; 4 Urza's Tower; 4 Mishra's Factory; 1 Strip Mine", new(Life: -8, Play: ["Sol Ring"])),
            new("Tacet", "2 Mind Stone; 3 Bottle Gnomes; 3 Yotian Soldier; 2 Phyrexian War Beast; 1 Juggernaut; 3 Su-Chi; 2 Patagia Golem; 1 Obsianus Golem; 1 Triskelion; 2 Phyrexian Hulk; 1 Teeka's Dragon; 1 Icy Manipulator; 2 Ancient Tomb; 3 Urza's Mine; 3 Urza's Power Plant; 3 Urza's Tower; 4 Mishra's Factory; 1 Stalking Stones; 1 Wasteland", new(Cards: 1, Life: -5, Play: ["Sol Ring", "Clockwork Gnomes"]))),
    ];
}
