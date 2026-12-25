namespace MTGWorld.Server;

/// <summary>
/// Creatures that keep up. One whose set has long been out has had another look at its deck: from the sixth set after its own it plays a
/// second form of it, with cards that have come out since. What it was about it still is about, but the wards and trinkets are gone. It counts
/// as one stronger then, and wears a rosette by which one can tell (the client's src/world/learned.ts goes by the same sets).
/// </summary>
public static class Learned
{
    /// <summary>So many sets after its own.</summary>
    public const int After = 6;

    const string Alpha = """
        Savannah Lions: 2 Order of Leitbur for 2 Lance; 2 Icatian Javelineers for 2 Blessing; 1 Thunder Spirit for 1 Green Ward; 1 Thunder Spirit for 1 Red Ward; 1 Swords to Plowshares for 1 Death Ward; 1 Swords to Plowshares for 1 Helm of Chatzuk
        Pearled Unicorn: 2 Kjeldoran Skyknight for 2 Healing Salve; 1 Thunder Spirit for 1 Farmstead; 1 Thunder Spirit for 1 White Ward; 1 Swords to Plowshares for 1 Ivory Cup; 1 Swords to Plowshares for 1 Circle of Protection: Blue; 1 Serra Angel for 1 Circle of Protection: Green; 1 Serra Angel for 1 Circle of Protection: Black
        White Knight: 3 Order of Leitbur for 3 Benalish Hero; 1 Swords to Plowshares for 1 Righteousness; 1 Swords to Plowshares for 1 Karma; 1 Thunder Spirit for 1 Black Ward; 1 Thunder Spirit for 1 Holy Armor; 1 Serra Angel for 1 Resurrection
        Personal Incarnation: 2 Swords to Plowshares for 2 Reverse Damage; 1 Seraph for 1 Guardian Angel; 1 Seraph for 1 Jade Monolith; 1 Serra Angel for 1 Soul Net; 1 Serra Angel for 1 Basalt Monolith; 2 Order of the White Shield for 2 Samite Healer
        Serra Angel: 1 Seraph for 1 Animate Wall; 1 Seraph for 1 Blessing; 1 Swords to Plowshares for 1 Guardian Angel; 1 Thunder Spirit for 1 Blue Ward; 2 Order of Leitbur for 2 Resurrection; 2 Thunder Spirit for 2 Mesa Pegasus
        Prodigal Sorcerer: 2 Zuran Spellcaster for 2 Merfolk of the Pearl Trident; 2 Serendib Efreet for 2 Psychic Venom; 1 Control Magic for 1 Animate Artifact; 1 Serendib Efreet for 1 Creature Bond; 1 Air Elemental for 1 Twiddle; 1 Air Elemental for 1 Jump; 1 Icy Manipulator for 1 Crystal Rod; 1 Psionic Blast for 1 Glasses of Urza
        Lord of Atlantis: 1 Lord of Atlantis for 1 Phantasmal Terrain; 2 River Merfolk for 2 Phantasmal Terrain; 2 Vodalian Soldiers for 2 Wall of Water; 1 Serendib Efreet for 1 Invisibility; 1 Serendib Efreet for 1 Clone; 1 Control Magic for 1 Lifetap; 1 Psionic Blast for 1 Mana Short
        Vesuvan Doppelganger: 2 Serendib Efreet for 2 Phantasmal Forces; 1 Serendib Efreet for 1 Living Wall; 1 Binding Grasp for 1 Copy Artifact; 1 Old Man of the Sea for 1 Illusionary Mask; 2 Su-Chi for 2 Wall of Air; 1 Control Magic for 1 Steal Artifact
        Air Elemental: 2 Serendib Efreet for 2 Phantasmal Forces; 2 Wind Spirit for 2 Wall of Air; 1 Control Magic for 1 Flight; 1 Control Magic for 1 Blue Elemental Blast; 1 Sibilant Spirit for 1 Howling Mine; 1 Boomerang for 1 Spell Blast
        Mahamoti Djinn: 2 Serendib Efreet for 2 Wall of Air; 2 Serendib Efreet for 2 Unsummon; 1 Mahamoti Djinn for 1 Mana Vault; 1 Sibilant Spirit for 1 Jayemdae Tome; 1 Binding Grasp for 1 Power Sink
        Royal Assassin: 2 Order of the Ebon Hand for 2 Frozen Shade; 2 Knight of Stromgald for 2 Wall of Bone; 1 Dark Banishing for 1 Weakness; 1 Dark Banishing for 1 Fear; 1 Abyssal Specter for 1 Word of Command; 1 Hymn to Tourach for 1 Disrupting Scepter; 1 Royal Assassin for 1 Meekstone
        Hypnotic Specter: 2 Order of the Ebon Hand for 2 Nether Shadow; 1 Abyssal Specter for 1 Will-o'-the-Wisp; 1 Abyssal Specter for 1 Dark Ritual; 2 Hymn to Tourach for 2 Sinkhole; 1 Hymn to Tourach for 1 Disrupting Scepter; 1 Juzám Djinn for 1 Unholy Strength; 1 Dark Banishing for 1 Demonic Tutor
        Sengir Vampire: 2 Krovikan Vampire for 2 Zombie Master; 2 Order of the Ebon Hand for 2 Scavenging Ghoul; 2 Dark Banishing for 2 Evil Presence; 1 Juzám Djinn for 1 Unholy Strength; 1 Terror for 1 Animate Dead; 1 Terror for 1 Raise Dead; 1 Abyssal Specter for 1 Throne of Bone
        Nightmare: 2 Order of the Ebon Hand for 2 Drudge Skeletons; 1 Dark Banishing for 1 Howl from Beyond; 1 Dark Banishing for 1 Cursed Land; 1 Abyssal Specter for 1 Kormus Bell; 1 Hymn to Tourach for 1 Dark Ritual; 1 Juzám Djinn for 1 Frozen Shade; 1 Juzám Djinn for 1 Bog Wraith
        Lord of the Pit: 1 Juzám Djinn for 1 The Hive; 1 Hymn to Tourach for 1 Dark Ritual; 1 Breeding Pit for 1 Will-o'-the-Wisp; 1 Dark Banishing for 1 Will-o'-the-Wisp; 2 Abyssal Specter for 2 Drudge Skeletons
        Goblin Balloon Brigade: 2 Lightning Bolt for 2 Earthbind; 2 Dragon Whelp for 2 Firebreathing; 2 Goblin Hero for 2 Dwarven Warriors; 1 Balduvian Barbarians for 1 Shatter; 1 Balduvian Barbarians for 1 Smoke; 1 Fireball for 1 Iron Star
        Goblin King: 2 Goblins of the Flarg for 2 Ironclaw Orcs; 2 Dragon Whelp for 2 Orcish Artillery; 1 Fireball for 1 Wheel of Fortune; 1 Goblin War Drums for 1 Orcish Oriflamme; 1 Balduvian Barbarians for 1 Gauntlet of Might; 1 Chain Lightning for 1 Black Vise
        Hurloon Minotaur: 2 Balduvian Barbarians for 2 Wall of Stone; 2 Dragon Whelp for 2 Wall of Fire; 1 Lightning Bolt for 1 Raging River; 1 Incinerate for 1 Burrowing; 1 Fireball for 1 Tunnel; 2 Goblin Mutant for 2 Stone Rain; 1 Mijae Djinn for 1 Dwarven Demolition Team
        Two-Headed Giant of Foriys: 1 Lightning Bolt for 1 Smoke; 1 Balduvian Barbarians for 1 Mana Flare; 1 Goblin Mutant for 1 Fork; 2 Granite Gargoyle for 2 Gray Ogre; 1 Two-Headed Giant of Foriys for 1 Dwarven Demolition Team; 1 Shivan Dragon for 1 Orcish Oriflamme; 1 Dragon Whelp for 1 Earth Elemental; 2 Fireball for 2 Sunglasses of Urza; 2 Mountain for 2 Plains
        Shivan Dragon: 1 Balduvian Barbarians for 1 Firebreathing; 2 Goblin Mutant for 2 Wall of Fire; 1 Dragon Whelp for 1 Gauntlet of Might; 1 Two-Headed Giant of Foriys for 1 Mana Flare; 1 Fireball for 1 Earthquake
        Llanowar Elves: 2 Fyndhorn Elves for 2 Shanodin Dryads; 1 Elvish Archers for 1 Shanodin Dryads; 2 Erhnam Djinn for 2 Ley Druid; 2 Whirling Dervish for 2 Verduran Enchantress; 2 Giant Growth for 2 Wild Growth; 1 Erhnam Djinn for 1 Wanderlust; 1 Fyndhorn Elder for 1 Instill Energy; 1 Giant Growth for 1 Regeneration
        Grizzly Bears: 2 Balduvian Bears for 2 Wall of Wood; 1 Balduvian Bears for 1 Timber Wolves; 1 Erhnam Djinn for 1 Regeneration; 1 Erhnam Djinn for 1 Fog; 2 Llanowar Elves for 2 Stream of Life; 1 Craw Wurm for 1 Tranquility; 1 Giant Growth for 1 Wooden Sphere
        Giant Spider: 2 Woolly Spider for 2 Wall of Brambles; 1 Woolly Spider for 1 Kudzu; 2 Fyndhorn Elves for 2 Web; 1 Cockatrice for 1 Lure; 2 Erhnam Djinn for 2 Wall of Wood; 1 Giant Growth for 1 Regeneration; 1 Giant Growth for 1 Camouflage; 1 Craw Wurm for 1 Fog; 1 Giant Growth for 1 Meekstone
        Craw Wurm: 1 Johtull Wurm for 1 Lure; 1 Johtull Wurm for 1 Dingus Egg; 1 Scaled Wurm for 1 Berserk; 2 Erhnam Djinn for 2 Wall of Ice; 2 Fyndhorn Elves for 2 Ice Storm; 1 Giant Growth for 1 Regrowth
        Force of Nature: 2 Erhnam Djinn for 2 Gaea's Liege; 1 Erhnam Djinn for 1 Living Lands; 2 Fyndhorn Elves for 2 Wild Growth; 1 Force of Nature for 1 Tsunami; 1 Craw Wurm for 1 Regrowth
        Juggernaut: 2 Su-Chi for 2 Black Vise; 1 Su-Chi for 1 Rod of Ruin; 1 Su-Chi for 1 Ankh of Mishra; 1 Triskelion for 1 Winter Orb; 1 Triskelion for 1 Mana Vault; 3 Mishra's Factory for 3 Plains
        Clockwork Beast: 2 Clockwork Avian for 2 Copper Tablet; 2 Su-Chi for 2 Howling Mine; 1 Su-Chi for 1 The Hive; 1 Triskelion for 1 Library of Leng; 1 Juggernaut for 1 Living Wall; 1 Icy Manipulator for 1 Black Vise; 2 Mishra's Factory for 2 Island
        Obsianus Golem: 2 Su-Chi for 2 Living Wall; 2 Su-Chi for 2 Gauntlet of Might; 1 Triskelion for 1 Forcefield; 1 Triskelion for 1 Rod of Ruin; 1 Juggernaut for 1 Jade Monolith; 2 Mishra's Factory for 2 Mountain
        Living Wall: 2 Su-Chi for 2 Glasses of Urza; 1 Juggernaut for 1 Conservator; 1 Juggernaut for 1 Meekstone; 1 Triskelion for 1 Howling Mine; 2 Walking Wall for 2 The Hive
        Jade Statue: 2 Su-Chi for 2 Kormus Bell; 1 Su-Chi for 1 Soul Net; 1 Juggernaut for 1 Cyclopean Tomb; 1 Juggernaut for 1 Jade Monolith; 1 Triskelion for 1 Conservator; 2 Mishra's Factory for 2 Swamp
        """;

    const string ArabianNights = """
        Serendib Efreet: 1 Mahamoti Djinn for 1 Island Fish Jasconius; 1 Control Magic for 1 Dandân; 1 Control Magic for 1 Sindbad; 2 Air Elemental for 2 Giant Tortoise; 1 Wind Spirit for 1 Unstable Mutation
        Juzám Djinn: 3 Order of the Ebon Hand for 3 Erg Raiders; 2 Hypnotic Specter for 2 Junún Efreet; 2 Sengir Vampire for 2 Hasran Ogress; 1 Ihsan's Shade for 1 Guardian Beast; 1 Dark Banishing for 1 El-Hajjâj; 1 Dark Banishing for 1 Sorceress Queen; 1 Hymn to Tourach for 1 Dark Ritual
        Kird Ape: 1 Lightning Bolt for 1 Desert Nomads; 2 Balduvian Barbarians for 2 Desert Nomads; 2 Dragon Whelp for 2 Bird Maiden; 1 Fireball for 1 Bird Maiden; 1 Goblin Mutant for 1 Flying Carpet; 2 Goblin Mutant for 2 Brass Man; 1 Taiga for 1 Desert; 1 Mountain for 1 Desert
        Ali from Cairo: 1 Ali from Cairo for 1 Dancing Scimitar; 1 Goblin Mutant for 1 Ali Baba; 1 Balduvian Barbarians for 1 Jandor's Saddlebags; 2 Balduvian Barbarians for 2 Aladdin; 1 Shivan Dragon for 1 Aladdin's Ring; 2 Dragon Whelp for 2 Brass Man; 1 Mountain for 1 Bazaar of Baghdad
        Erhnam Djinn: 1 Autumn Willow for 1 Singing Tree; 2 Whirling Dervish for 2 Nafs Asp; 2 Spectral Bears for 2 Wyluli Wolf; 1 Giant Growth for 1 Drop of Honey; 1 Craw Wurm for 1 Desert Twister; 1 Force of Nature for 1 War Mammoth; 1 Forest for 1 Elephant Graveyard
        """;

    const string Antiquities = """
        Triskelion: 1 Triskelion for 1 Rocket Launcher; 2 Juggernaut for 2 Primal Clay; 2 Juggernaut for 2 Wall of Spears; 2 Su-Chi for 2 Grapeshot Catapult; 1 Su-Chi for 1 Clay Statue; 2 Phyrexian War Beast for 2 Brass Man; 1 Mishra's Factory for 1 Strip Mine; 3 Mishra's Factory for 3 Wastes
        Su-Chi: 3 Juggernaut for 3 Onulet; 1 Juggernaut for 1 Battering Ram; 3 Phyrexian War Beast for 3 Yotian Soldier; 1 Triskelion for 1 Battering Ram; 1 Triskelion for 1 Tawnos's Coffin; 1 Serrated Arrows for 1 Jalum Tome; 1 Icy Manipulator for 1 Mightstone
        Colossus of Sardia: 2 Su-Chi for 2 Jandor's Saddlebags; 1 Su-Chi for 1 The Hive; 1 Triskelion for 1 Living Wall; 2 Phyrexian War Beast for 2 Shapeshifter; 2 Juggernaut for 2 Primal Clay; 1 Juggernaut for 1 Mishra's War Machine; 1 Sol Ring for 1 Candelabra of Tawnos
        Ornithopter: 2 Phyrexian War Beast for 2 Battering Ram; 1 Tetravus for 1 Flying Carpet; 1 Tetravus for 1 Amulet of Kroog; 2 Su-Chi for 2 Tawnos's Weaponry; 1 Triskelion for 1 Coral Helm; 1 Triskelion for 1 Grapeshot Catapult; 2 Aesthir Glider for 2 Mightstone; 4 Mishra's Factory for 4 Wastes
        Atog: 1 Lightning Bolt for 1 Orcish Mechanics; 2 Phyrexian War Beast for 2 Orcish Mechanics; 2 Su-Chi for 2 Dwarven Weaponsmith; 2 Juggernaut for 2 Onulet; 1 Juggernaut for 1 Goblin Artisans; 1 Phyrexian War Beast for 1 Tablet of Epityr; 1 Aesthir Glider for 1 The Rack; 1 Fireball for 1 Black Vise; 3 Mishra's Factory for 3 Mountain
        """;

    const string Legends = """
        Nicol Bolas: 1 Dark Banishing for 1 Gwendlyn Di Corci; 1 Dark Banishing for 1 Mirror Universe; 1 Abyssal Specter for 1 Tor Wauki; 1 Kaervek's Torch for 1 Tor Wauki; 2 Sengir Vampire for 2 Dragon Whelp; 1 Fellwar Stone for 1 Tetsuo Umezawa
        Dakkon Blackblade: 1 Dakkon Blackblade for 1 Tobias Andrion; 1 Swords to Plowshares for 1 Sword of the Ages; 2 Serra Angel for 2 Keepers of the Faith; 1 Serra Angel for 1 D'Avenant Archer; 2 Serendib Efreet for 2 Azure Drake; 1 Control Magic for 1 Ramirez DePietro; 1 Dark Banishing for 1 Land Tax
        Jedit Ojanen: 2 Order of Leitbur for 2 Tundra Wolves; 2 Serra Angel for 2 Amrou Kithkin; 2 Thunder Spirit for 2 Osai Vultures; 1 Swords to Plowshares for 1 Righteous Avengers; 1 Swords to Plowshares for 1 Kasimir the Lone Wolf; 1 Swords to Plowshares for 1 Divine Transformation; 1 Serendib Efreet for 1 Gosta Dirk; 1 Serendib Efreet for 1 Hunding Gjornersen
        Sol'kanar the Swamp King: 3 Hypnotic Specter for 3 Lost Soul; 2 Order of the Ebon Hand for 2 Zombie Master; 2 Knight of Stromgald for 2 Walking Dead; 2 Dark Banishing for 2 Evil Presence; 1 Lightning Bolt for 1 Syphon Soul; 1 Lightning Bolt for 1 Underworld Dreams; 1 Sengir Vampire for 1 Giant Slug; 1 Abyssal Specter for 1 Headless Horseman
        Killer Bees: 1 Erhnam Djinn for 1 Cocoon; 1 Erhnam Djinn for 1 Storm Seeker; 1 Erhnam Djinn for 1 Winter Blast; 2 Fyndhorn Elves for 2 Wild Growth; 2 Quirion Elves for 2 Hornet Cobra; 1 Autumn Willow for 1 Willow Satyr; 1 Giant Growth for 1 Concordant Crossroads
        """;

    const string Dark = """
        Preacher: 2 Order of Leitbur for 2 Pikemen; 2 Order of the White Shield for 2 Keepers of the Faith; 1 Serra Angel for 1 Exorcist; 1 Archangel for 1 Knights of Thorn; 1 Swords to Plowshares for 1 Holy Light; 2 Pacifism for 2 Brainwash
        Leviathan: 1 Mahamoti Djinn for 1 Island Fish Jasconius; 2 Man-o'-War for 2 Phantasmal Terrain; 1 Man-o'-War for 1 Drowned; 2 Air Elemental for 2 Segovian Leviathan; 1 Waterspout Djinn for 1 Water Wurm; 1 Control Magic for 1 Flood; 1 Control Magic for 1 Amnesia; 2 Serendib Efreet for 2 Tangle Kelp
        Uncle Istvan: 2 Order of the Ebon Hand for 2 Bog Rats; 2 Nekrataal for 2 Murk Dwellers; 2 Dark Banishing for 2 Rag Man; 1 Sengir Vampire for 1 Frankenstein's Monster; 1 Terror for 1 Runesword; 1 Hymn to Tourach for 1 Word of Binding; 1 Drain Life for 1 Season of the Witch; 1 Juzám Djinn for 1 Cyclopean Mummy
        Ball Lightning: 1 Ball Lightning for 1 Mana Clash; 1 Lightning Bolt for 1 Goblins of the Flarg; 1 Goblin Elite Infantry for 1 Goblins of the Flarg; 1 Fireball for 1 Fissure; 1 Balduvian Horde for 1 Eternal Flame; 3 Balduvian Barbarians for 3 Blazing Effigy; 1 Balduvian Horde for 1 Blood Moon; 2 Suq'Ata Lancer for 2 Fire Drake; 1 Viashino Sandstalker for 1 Orc General; 1 Viashino Sandstalker for 1 Blood Lust
        Elves of Deep Shadow: 2 River Boa for 2 Tracker; 1 Quirion Ranger for 1 Savaen Elves; 2 Erhnam Djinn for 2 Spitting Slug; 1 Erhnam Djinn for 1 Wormwood Treefolk; 2 Nekrataal for 2 Scarwood Bandits; 1 Hypnotic Specter for 1 Marsh Viper; 1 Dark Banishing for 1 Venom; 1 Terror for 1 Dark Heart of the Wood
        """;

    const string FallenEmpires = """
        Order of Leitbur: 2 Serra Angel for 2 Icatian Town; 1 Archangel for 1 Angelic Voices; 1 Swords to Plowshares for 1 Farrel's Mantle; 1 Swords to Plowshares for 1 Icatian Moneychanger; 1 Swords to Plowshares for 1 Icatian Phalanx; 1 Thunder Spirit for 1 Farrelite Priest; 1 Thunder Spirit for 1 Icatian Infantry; 1 Empyrial Armor for 1 Icatian Skirmishers
        Homarid: 1 Homarid Warrior for 1 Homarid Shaman; 2 Man-o'-War for 2 River Merfolk; 1 Man-o'-War for 1 High Tide; 1 Control Magic for 1 Homarid Spawning Bed; 1 Control Magic for 1 Tidal Influence; 1 Ophidian for 1 Vodalian Mage; 1 Waterspout Djinn for 1 Vodalian Knights; 1 Air Elemental for 1 Vodalian Soldiers; 2 Serendib Efreet for 2 Vodalian War Machine; 2 Island for 2 Svyelunite Temple
        Order of the Ebon Hand: 2 Hypnotic Specter for 2 Initiates of the Ebon Hand; 2 Nekrataal for 2 Necrite; 2 Dark Banishing for 2 Mindstab Thrull; 1 Terror for 1 Breeding Pit; 1 Terror for 1 Soul Exchange; 1 Sengir Vampire for 1 Ebon Praetor; 1 Hymn to Tourach for 1 Thrull Retainer; 1 Juzám Djinn for 1 Thrull Wizard; 1 Bad Moon for 1 Armor Thrull
        Orgg: 3 Suq'Ata Lancer for 3 Ironclaw Orcs; 2 Balduvian Horde for 2 Orcish Veteran; 1 Lightning Bolt for 1 Goblin Chirurgeon; 1 Balduvian Barbarians for 1 Goblin Chirurgeon; 1 Balduvian Barbarians for 1 Goblin Flotilla; 1 Balduvian Barbarians for 1 Orc General; 1 Goblin Elite Infantry for 1 Goblin War Drums; 1 Goblin Elite Infantry for 1 Goblin Grenade; 1 Fireball for 1 Orcish Artillery; 2 Mountain for 2 Dwarven Ruins
        Thallid: 2 River Boa for 2 Elvish Farmer; 1 River Boa for 1 Thelonite Druid; 1 Erhnam Djinn for 1 Fungal Bloom; 1 Erhnam Djinn for 1 Night Soil; 1 Erhnam Djinn for 1 Desert Twister; 1 Giant Growth for 1 Spore Cloud; 1 Giant Growth for 1 Elven Lyre; 2 Fyndhorn Elves for 2 Thallid Devourer; 1 Autumn Willow for 1 Elvish Hunter; 2 Forest for 2 Havenwood Battleground
        """;

    const string IceAge = """
        Blinking Spirit: 1 Swords to Plowshares for 1 Caribou Range; 1 Soltari Priest for 1 Arctic Foxes; 1 Soltari Priest for 1 Snow Hound; 1 Thunder Spirit for 1 Hipparion; 1 Serra Angel for 1 Lost Order of Jarkeld; 1 Serra Angel for 1 Kjeldoran Royal Guard; 1 Archangel for 1 Kjeldoran Skycaptain
        Polar Kraken: 2 Man-o'-War for 2 Balduvian Conjurer; 1 Air Elemental for 1 Illusionary Forces; 2 Control Magic for 2 Snowfall; 1 Capsize for 1 Icy Prison; 1 Tradewind Rider for 1 Snow Fortress; 1 Mahamoti Djinn for 1 Glacial Wall; 1 Sibilant Spirit for 1 Basalt Monolith
        Knight of Stromgald: 2 Dauthi Slayer for 2 Legions of Lim-Dûl; 2 Dauthi Horror for 2 Stromgald Cabal; 1 Nekrataal for 1 Moor Fiend; 1 Nekrataal for 1 Dread Wight; 1 Diabolic Edict for 1 Soul Burn; 1 Diabolic Edict for 1 Dance of the Dead; 1 Hypnotic Specter for 1 Minion of Tevesh Szat; 1 Bad Moon for 1 Dark Ritual
        Karplusan Yeti: 2 Goblin Elite Infantry for 2 Goblin Ski Patrol; 1 Balduvian Barbarians for 1 Grizzled Wolverine; 1 Mogg Fanatic for 1 Goblin Snowman; 1 Mogg Fanatic for 1 Karplusan Giant; 2 Suq'Ata Lancer for 2 Sabretooth Tiger; 1 Rathi Dragon for 1 Chaos Lord; 1 Fireball for 1 Meteor Shower; 1 Balduvian Horde for 1 Márton Stromgald
        Woolly Mammoths: 1 Erhnam Djinn for 1 War Mammoth; 1 Erhnam Djinn for 1 Wiitigo; 2 Trained Armodon for 2 Aurochs; 1 Overrun for 1 Stampede; 1 Verdant Force for 1 Scaled Wurm; 1 Giant Growth for 1 Fanatical Fever; 1 Giant Growth for 1 Venomous Breath; 1 Fyndhorn Elves for 1 Nature's Lore
        """;

    /// <summary>By the creature's name, the set from which on it has learned, and the deck it has then.</summary>
    public static readonly IReadOnlyDictionary<string, (int From, Rival Deck)> All = new[] { Alpha, ArabianNights, Antiquities, Legends, Dark, FallenEmpires, IceAge }
        .SelectMany((set, i) => set.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(x => (Name: x[..x.IndexOf(": ")], Swaps: x[(x.IndexOf(": ") + 2)..], From: i + After)))
        .ToDictionary(x => x.Name, x => (x.From, Rivals.All.First(r => r.Name == x.Name) is var was ? was.With($"{was.DeckName}, Revised", x.Swaps) : null));

    /// <summary>Whether a creature has, once so many sets are out.</summary>
    public static bool Has(string creature, int released) => All.TryGetValue(creature ?? "", out var x) && x.From <= released;
}
