namespace MTGWorld.Server;

/// <summary>The guardians of the passes: five between neighboring colors, and three on the ways to the Colorless middle, who play artifacts.</summary>
static class PassesGuardians
{
    public static readonly Guardian[] All =
    [
        // White and blue: a heron with a rubber stamp. Fliers, and reasons why you can't do that today.
        new("quibble", "Ferdinand Quibble",
            new("Please Take a Number", "3 Serendib Efreet; 3 Thunder Spirit; 3 Serra Angel; 2 Savannah Lions; 2 Azure Drake; 1 Mahamoti Djinn; 3 Swords to Plowshares; 2 Control Magic; 1 Disenchant; 1 Kismet; 1 Icy Manipulator; 1 Sol Ring; 4 Tundra; 7 Plains; 6 Island", new(Cards: 1, Life: -4)),
            new("Form 27-B, in Triplicate", "3 Order of Leitbur; 3 Serra Angel; 2 Serendib Efreet; 2 Blinking Spirit; 2 Wind Spirit; 1 Sibilant Spirit; 1 Seraph; 4 Swords to Plowshares; 2 Binding Grasp; 1 Kismet; 1 Icy Manipulator; 1 Fellwar Stone; 4 Tundra; 3 Adarkar Wastes; 1 Kjeldoran Outpost; 5 Plains; 4 Island", new(Cards: 1, Life: 5)),
            new("The Fee for the Fee", "3 Man-o'-War; 3 Serra Angel; 2 Tradewind Rider; 2 Paladin en-Vec; 2 Sky Spirit; 2 Thunder Spirit; 1 Archangel; 4 Swords to Plowshares; 1 Capsize; 1 Kismet; 1 Empyrial Armor; 1 Pacifism; 4 Tundra; 4 Adarkar Wastes; 5 Plains; 4 Island", new(Lands: 1, Cards: 1, House: "Sphere of Resistance"))),

        // Blue and black: a very small newt with a very large shadow, whose cards are mostly the shadow's.
        new("percival", "Percival Smalls",
            new("Something Behind You", "4 Hypnotic Specter; 3 Sengir Vampire; 2 Bog Wraith; 2 Frozen Shade; 2 Royal Assassin; 1 Juzám Djinn; 1 Vesuvan Doppelganger; 1 Nightmare; 3 Terror; 2 Psionic Blast; 1 Control Magic; 1 Dark Ritual; 4 Underground Sea; 9 Swamp; 4 Island", new(Life: -6, Play: ["Nether Shadow"])),
            new("Gregory Did That", "3 Abyssal Specter; 3 Hypnotic Specter; 3 Order of the Ebon Hand; 2 Sengir Vampire; 2 Hoar Shade; 1 Ihsan's Shade; 1 Baron Sengir; 3 Hymn to Tourach; 3 Dark Banishing; 1 Psionic Blast; 1 Control Magic; 4 Underground Sea; 3 Underground River; 8 Swamp; 2 Island", new(Life: -6, Play: ["Frozen Shade"])),
            new("The Taller Half", "3 Dauthi Slayer; 3 Dauthi Horror; 2 Dauthi Marauder; 2 Thalakos Mistfolk; 2 Phantom Warrior; 2 Hypnotic Specter; 1 Dauthi Mercenary; 1 Dauthi Warlord; 2 Diabolic Edict; 2 Hymn to Tourach; 1 Bad Moon; 1 Terror; 1 Curiosity; 4 Underground Sea; 3 Underground River; 8 Swamp; 2 Island", new(Cards: 1, Life: 5, Play: ["Dauthi Marauder"]))),

        // Black and red: a demon who cooks. Everything is burned.
        new("brimble", "Chef Brimble",
            new("The Set Menu", "3 Cuombajj Witches; 3 Sedge Troll; 2 Erg Raiders; 2 Granite Gargoyle; 2 Dragon Whelp; 2 Sengir Vampire; 1 Shivan Dragon; 3 Lightning Bolt; 2 Chain Lightning; 2 Fireball; 1 Terror; 4 Badlands; 7 Mountain; 6 Swamp", new(House: "Copper Tablet")),
            new("Everything Is Overdone", "3 Knight of Stromgald; 3 Sedge Troll; 2 Storm Shaman; 2 Balduvian Horde; 2 Sengir Vampire; 1 Krovikan Vampire; 1 Shivan Dragon; 4 Lightning Bolt; 3 Incinerate; 1 Fireball; 1 Aeolipile; 4 Badlands; 3 Sulfurous Springs; 5 Swamp; 5 Mountain", new(Lands: 1, Cards: 1)),
            new("Second-Degree Dinner", "3 Mogg Fanatic; 3 Suq'Ata Lancer; 2 Fireslinger; 2 Fallen Askari; 2 Nekrataal; 1 Shard Phoenix; 1 Shivan Dragon; 4 Lightning Bolt; 3 Incinerate; 1 Kaervek's Torch; 1 Cursed Scroll; 4 Badlands; 3 Sulfurous Springs; 4 Swamp; 6 Mountain", new(Life: 10, House: "Furnace of Rath"))),

        // Red and green: a grandmother who knits, and her very large grandchildren.
        new("nana", "Nana Thunderhoof",
            new("The Children Are Only Playing", "4 Kird Ape; 3 Llanowar Elves; 3 Erhnam Djinn; 2 War Mammoth; 2 Craw Wurm; 1 Two-Headed Giant of Foriys; 1 Force of Nature; 3 Lightning Bolt; 1 Disintegrate; 2 Giant Growth; 1 Wild Growth; 4 Taiga; 9 Forest; 4 Mountain", new(Lands: 1)),
            new("Second Helpings", "3 Fyndhorn Elves; 3 Gorilla Chieftain; 2 Kird Ape; 2 Erhnam Djinn; 2 Balduvian Horde; 2 Johtull Wurm; 1 Lhurgoyf; 1 Orgg; 1 Autumn Willow; 1 Scaled Wurm; 2 Fireball; 2 Lightning Bolt; 1 Incinerate; 4 Taiga; 3 Karplusan Forest; 7 Forest; 3 Mountain", new(House: "Mana Flare")),
            new("Nobody Sits Still", "3 Kird Ape; 3 Fyndhorn Elves; 3 Trained Armodon; 2 River Boa; 2 Erhnam Djinn; 2 Spined Wurm; 1 Uktabi Orangutan; 1 Carnassid; 1 Verdant Force; 1 Overrun; 3 Lightning Bolt; 1 Fireball; 4 Taiga; 3 Karplusan Forest; 8 Forest; 2 Mountain", new(Lands: 1, Life: -5, House: "Concordant Crossroads"))),

        // Green and white: a knight who has stood so long that he is mostly hedge. Old names, old trees.
        new("oswin", "Sir Oswin Overgrown",
            new("Still Here", "4 Llanowar Elves; 2 Elvish Archers; 2 Moorish Cavalry; 2 Jasmine Boreal; 2 Serra Angel; 1 Argothian Treefolk; 1 Sir Shandlar of Eberyn; 1 Torsten Von Ursus; 1 Lady Caleria; 3 Swords to Plowshares; 2 Wild Growth; 1 Spirit Link; 1 Disenchant; 4 Savannah; 8 Forest; 5 Plains", new(Play: ["Birds of Paradise"])),
            new("Moss Takes Its Time", "4 Fyndhorn Elves; 2 Thallid; 2 Spectral Bears; 2 Wormwood Treefolk; 2 Yavimaya Ancients; 2 Serra Angel; 1 Whip Vine; 1 Kaysa; 1 Autumn Willow; 1 Seraph; 3 Swords to Plowshares; 1 Icatian Town; 1 Nature's Lore; 4 Savannah; 4 Brushland; 1 Kjeldoran Outpost; 6 Forest; 2 Plains", new(Lands: 1, Life: 5)),
            new("Four Hundred Springs", "3 Fyndhorn Elves; 3 Wall of Blossoms; 1 Wall of Roots; 2 Spike Feeder; 2 Redwood Treefolk; 2 Serra Angel; 2 Archangel; 1 Maro; 1 Spike Weaver; 1 Scragnoth; 1 Verdant Force; 3 Swords to Plowshares; 1 Sacred Mesa; 4 Savannah; 4 Brushland; 6 Forest; 3 Plains", new(Life: 10, Play: ["Birds of Paradise", "Wall of Roots"]))),

        // White and artifacts: a door, and its family of walls. The last deck is made for its own portcullis: hardly a creature in it, but for things that turn into one.
        new("lintel", "Lintel",
            new("Knock First", "3 Yotian Soldier; 3 Su-Chi; 3 Serra Angel; 2 Wall of Spears; 2 Wall of Swords; 1 Living Wall; 1 Triskelion; 2 Jade Statue; 2 Icy Manipulator; 3 Swords to Plowshares; 1 Sol Ring; 3 Mishra's Factory; 14 Plains", new(Life: 5)),
            new("Who's There?", "3 Serra Angel; 2 Shield Sphere; 2 Phyrexian War Beast; 2 Su-Chi; 2 Abbey Gargoyles; 1 Walking Wall; 1 Soldevi Simulacrum; 1 Snow Fortress; 1 Triskelion; 1 Jade Statue; 2 Serrated Arrows; 3 Swords to Plowshares; 1 Icy Manipulator; 1 Sol Ring; 4 Mishra's Factory; 1 Kjeldoran Outpost; 12 Plains", new(Life: 5, Play: ["Walking Wall"])),
            new("The Portcullis Is Down", "2 Serra Angel; 1 Archangel; 1 Triskelion; 3 Jade Statue; 3 Chimeric Sphere; 4 Swords to Plowshares; 2 Cursed Scroll; 2 Icy Manipulator; 2 Mind Stone; 1 Serrated Arrows; 1 Wrath of God; 1 Sol Ring; 4 Mishra's Factory; 2 Stalking Stones; 11 Plains", new(Lands: 1, Cards: 1, House: "Portcullis"))),

        // Blue and artifacts: a hermit crab with a cabinet of curiosities on her back. One of each, always; islands don't count.
        new("ottoline", "Ottoline Oddment",
            new("One of Everything", "1 Flying Men; 1 Brass Man; 1 Old Man of the Sea; 1 Serendib Efreet; 1 Prodigal Sorcerer; 1 Phantom Monster; 1 Dancing Scimitar; 1 Su-Chi; 1 Juggernaut; 1 Clockwork Avian; 1 Air Elemental; 1 Vesuvan Doppelganger; 1 Mahamoti Djinn; 1 Tetravus; 1 Triskelion; 1 Control Magic; 1 Steal Artifact; 1 Psionic Blast; 1 Icy Manipulator; 1 Rod of Ruin; 1 Jayemdae Tome; 1 The Hive; 1 Sol Ring; 1 Library of Alexandria; 1 Mishra's Factory; 1 Urza's Mine; 1 Urza's Power Plant; 1 Urza's Tower; 12 Island", new(Cards: 1)),
            new("The Catalog", "1 Shield Sphere; 1 Flying Men; 1 Old Man of the Sea; 1 Serendib Efreet; 1 Zuran Spellcaster; 1 Phyrexian War Beast; 1 Su-Chi; 1 Soldevi Golem; 1 Clockwork Steed; 1 Wind Spirit; 1 Vesuvan Doppelganger; 1 Mahamoti Djinn; 1 Sibilant Spirit; 1 Tetravus; 1 Triskelion; 1 Control Magic; 1 Binding Grasp; 1 Ray of Command; 1 Psionic Blast; 1 Serrated Arrows; 1 Icy Manipulator; 1 Jester's Cap; 1 Sol Ring; 1 Library of Alexandria; 1 Mishra's Factory; 1 Soldevi Excavations; 1 Urza's Mine; 1 Urza's Power Plant; 1 Urza's Tower; 11 Island", new(Cards: 1, House: "Howling Mine")),
            new("Complete, but for You", "1 Man-o'-War; 1 Ophidian; 1 Old Man of the Sea; 1 Serendib Efreet; 1 Phyrexian War Beast; 1 Su-Chi; 1 Tradewind Rider; 1 Rootwater Matriarch; 1 Rainbow Efreet; 1 Vesuvan Doppelganger; 1 Silver Wyvern; 1 Thopter Squadron; 1 Mahamoti Djinn; 1 Tetravus; 1 Triskelion; 1 Control Magic; 1 Abduction; 1 Binding Grasp; 1 Capsize; 1 Psionic Blast; 1 Cursed Scroll; 1 Mind Stone; 1 Sol Ring; 1 Library of Alexandria; 1 Mishra's Factory; 1 Quicksand; 1 Soldevi Excavations; 1 Stalking Stones; 12 Island", new(Lands: 1, Cards: 2, Play: ["Icy Manipulator"]))),

        // Red and artifacts: a tin toy that believes it is a juggernaut, and has brought several.
        new("gormagog", "Gormagog the Unstoppable",
            new("Avalanche, Pocket Size", "4 Juggernaut; 3 Dragon Engine; 2 Brass Man; 2 Atog; 2 Su-Chi; 1 Clockwork Beast; 1 Triskelion; 4 Lightning Bolt; 1 Fireball; 2 Black Vise; 1 Sol Ring; 3 Mishra's Factory; 14 Mountain", new(Play: ["Ornithopter", "Ornithopter"])),
            new("Wound Too Tight", "3 Juggernaut; 3 Phyrexian War Beast; 2 Ball Lightning; 2 Clockwork Steed; 1 Soldevi Sentry; 1 Atog; 1 Clockwork Swarm; 1 Clockwork Avian; 1 Clockwork Beast; 1 Triskelion; 3 Lightning Bolt; 2 Incinerate; 1 Black Vise; 1 Sol Ring; 4 Mishra's Factory; 13 Mountain", new(Life: -9, Play: ["Ornithopter", "Aesthir Glider"])),
            new("Nine Inches of Doom", "2 Juggernaut; 2 Mogg Fanatic; 2 Jackal Pup; 2 Ornithopter; 2 Phyrexian War Beast; 2 Patchwork Gnomes; 2 Goblin Digging Team; 1 Su-Chi; 2 Obsianus Golem; 1 Thopter Squadron; 1 Triskelion; 2 Lightning Bolt; 1 Incinerate; 1 Shatter; 2 Mishra's Factory; 15 Mountain", new(Life: -10, Play: ["Juggernaut"]))),
    ];
}
