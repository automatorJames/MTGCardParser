namespace MTGWorld.Server;

static class AlphaRivals
{
    public static readonly Rival[] All =
    [
        // White
        new("Savannah Lions", "Pride of the Plains", "4 Savannah Lions; 4 Benalish Hero; 3 Mesa Pegasus; 2 Pearled Unicorn; 2 Lance; 2 Blessing; 2 Holy Strength; 1 Crusade; 1 Green Ward; 1 Red Ward; 1 Death Ward; 1 Helm of Chatzuk; 14 Plains; 2 Savannah"),
        new("Pearled Unicorn", "The Quiet Herd", "4 Pearled Unicorn; 4 Mesa Pegasus; 3 Samite Healer; 1 Benalish Hero; 1 Wall of Swords; 1 Circle of Protection: White; 1 Circle of Protection: Blue; 1 Circle of Protection: Black; 1 Circle of Protection: Red; 1 Circle of Protection: Green; 2 Healing Salve; 1 Farmstead; 1 White Ward; 1 Ivory Cup; 17 Plains"),
        new("White Knight", "The Order of the White Star", "4 White Knight; 3 Northern Paladin; 3 Benalish Hero; 2 Veteran Bodyguard; 2 Crusade; 2 Swords to Plowshares; 1 Righteousness; 1 Karma; 1 Black Ward; 1 Holy Armor; 1 Disenchant; 1 Resurrection; 1 Armageddon; 17 Plains"),
        new("Personal Incarnation", "The Suffering Avatar", "3 Personal Incarnation; 2 Veteran Bodyguard; 2 Pearled Unicorn; 2 Samite Healer; 2 Wall of Swords; 1 Northern Paladin; 2 Swords to Plowshares; 2 Reverse Damage; 1 Guardian Angel; 1 Castle; 1 Wrath of God; 1 Forcefield; 1 Jade Monolith; 1 Soul Net; 1 Basalt Monolith; 17 Plains"),
        new("Serra Angel", "Wings of Serra", "4 Serra Angel; 4 Mesa Pegasus; 2 White Knight; 2 Wall of Swords; 1 Animate Wall; 3 Swords to Plowshares; 2 Resurrection; 1 Crusade; 1 Blessing; 1 Guardian Angel; 1 Blue Ward; 1 Sol Ring; 15 Plains; 2 Tundra"),
        // Blue
        new("Prodigal Sorcerer", "One Point at a Time", "4 Prodigal Sorcerer; 2 Pirate Ship; 3 Wall of Water; 2 Merfolk of the Pearl Trident; 1 Phantom Monster; 2 Rod of Ruin; 1 Animate Artifact; 2 Psychic Venom; 1 Creature Bond; 1 Twiddle; 1 Jump; 1 Copper Tablet; 1 Crystal Rod; 1 Glasses of Urza; 17 Island"),
        new("Lord of Atlantis", "The Drowned Court", "3 Lord of Atlantis; 4 Merfolk of the Pearl Trident; 2 Sea Serpent; 2 Water Elemental; 2 Wall of Water; 1 Clone; 3 Phantasmal Terrain; 1 Invisibility; 1 Lifetap; 2 Unsummon; 1 Counterspell; 1 Mana Short; 16 Island; 1 Tropical Island"),
        new("Vesuvan Doppelganger", "Anyone but Myself", "3 Vesuvan Doppelganger; 3 Clone; 2 Phantasmal Forces; 2 Phantom Monster; 2 Wall of Air; 2 Juggernaut; 1 Water Elemental; 1 Living Wall; 2 Control Magic; 1 Copy Artifact; 1 Steal Artifact; 1 Illusionary Mask; 2 Counterspell; 16 Island; 1 Underground Sea"),
        new("Air Elemental", "High Weather", "4 Air Elemental; 4 Phantom Monster; 2 Phantasmal Forces; 2 Wall of Air; 1 Water Elemental; 1 Flight; 2 Unsummon; 2 Psionic Blast; 2 Counterspell; 1 Spell Blast; 1 Blue Elemental Blast; 1 Howling Mine; 17 Island"),
        new("Mahamoti Djinn", "Three Wishes", "3 Mahamoti Djinn; 2 Air Elemental; 2 Phantom Monster; 2 Wall of Air; 2 Prodigal Sorcerer; 2 Control Magic; 1 Braingeyser; 1 Psionic Blast; 2 Counterspell; 1 Power Sink; 2 Unsummon; 1 Jayemdae Tome; 1 Mana Vault; 1 Sol Ring; 15 Island; 2 Volcanic Island"),
        // Black
        new("Royal Assassin", "A Quiet Word", "3 Royal Assassin; 3 Nettling Imp; 2 Black Knight; 2 Frozen Shade; 2 Wall of Bone; 2 Icy Manipulator; 2 Paralyze; 2 Terror; 1 Weakness; 1 Fear; 1 Word of Command; 1 Disrupting Scepter; 1 Meekstone; 17 Swamp"),
        new("Hypnotic Specter", "Empty Hands", "4 Hypnotic Specter; 3 Black Knight; 2 Nether Shadow; 1 Will-o'-the-Wisp; 3 Dark Ritual; 2 Mind Twist; 2 Sinkhole; 2 Terror; 1 Disrupting Scepter; 1 Demonic Tutor; 1 Bad Moon; 1 Unholy Strength; 17 Swamp"),
        new("Sengir Vampire", "The Baron's Guests", "4 Sengir Vampire; 2 Zombie Master; 3 Scathe Zombies; 2 Scavenging Ghoul; 2 Will-o'-the-Wisp; 2 Drain Life; 1 Pestilence; 2 Evil Presence; 1 Unholy Strength; 1 Animate Dead; 1 Raise Dead; 1 Dark Ritual; 1 Throne of Bone; 17 Swamp"),
        new("Nightmare", "Twenty Swamps", "4 Nightmare; 3 Frozen Shade; 2 Bog Wraith; 2 Drudge Skeletons; 2 Drain Life; 2 Terror; 1 Howl from Beyond; 1 Cursed Land; 1 Bad Moon; 1 Kormus Bell; 1 Dark Ritual; 16 Swamp; 1 Scrubland; 1 Underground Sea; 1 Badlands; 1 Bayou"),
        new("Lord of the Pit", "What the Pit Is Owed", "2 Lord of the Pit; 1 Nightmare; 3 Sengir Vampire; 2 Hypnotic Specter; 1 Black Knight; 4 Drudge Skeletons; 2 Will-o'-the-Wisp; 1 Royal Assassin; 3 Terror; 1 Drain Life; 1 The Hive; 1 Dark Ritual; 1 Sol Ring; 17 Swamp"),
        // Red
        new("Goblin Balloon Brigade", "What Goes Up", "4 Goblin Balloon Brigade; 2 Mons's Goblin Raiders; 2 Gray Ogre; 2 Dwarven Warriors; 2 Granite Gargoyle; 2 Roc of Kher Ridges; 2 Stone Giant; 2 Earthbind; 2 Firebreathing; 1 Shatter; 1 Smoke; 1 Iron Star; 17 Mountain"),
        new("Goblin King", "The Goblin Court", "4 Goblin King; 4 Mons's Goblin Raiders; 4 Goblin Balloon Brigade; 2 Ironclaw Orcs; 2 Orcish Artillery; 3 Lightning Bolt; 1 Fireball; 1 Orcish Oriflamme; 1 Wheel of Fortune; 1 Gauntlet of Might; 1 Black Vise; 16 Mountain"),
        new("Hurloon Minotaur", "The Hurloon Herd", "4 Hurloon Minotaur; 3 Ironclaw Orcs; 2 Keldon Warlord; 1 Hill Giant; 1 Dwarven Demolition Team; 2 Wall of Stone; 2 Wall of Fire; 1 Orcish Oriflamme; 1 Raging River; 1 Burrowing; 1 Tunnel; 2 Disintegrate; 2 Stone Rain; 17 Mountain"),
        new("Two-Headed Giant of Foriys", "Two Heads Are Better", "3 Two-Headed Giant of Foriys; 2 Hill Giant; 2 Stone Giant; 1 Sedge Troll; 2 Uthden Troll; 2 Gray Ogre; 1 Earth Elemental; 1 Dwarven Demolition Team; 1 Orcish Oriflamme; 1 Lightning Bolt; 1 Disintegrate; 1 Earthquake; 1 Fork; 1 Mana Flare; 1 Smoke; 2 Sunglasses of Urza; 12 Mountain; 2 Badlands; 1 Plateau; 2 Plains"),
        new("Shivan Dragon", "The Fires of Shiv", "4 Shivan Dragon; 3 Dragon Whelp; 2 Rock Hydra; 2 Granite Gargoyle; 2 Wall of Fire; 1 Fire Elemental; 3 Lightning Bolt; 2 Fireball; 1 Earthquake; 1 Firebreathing; 1 Gauntlet of Might; 1 Mana Flare; 17 Mountain"),
        // Green
        new("Llanowar Elves", "The Kindred of Llanowar", "4 Llanowar Elves; 3 Elvish Archers; 3 Shanodin Dryads; 2 Scryb Sprites; 2 Ley Druid; 2 Verduran Enchantress; 2 Aspect of Wolf; 2 Wild Growth; 1 Instill Energy; 1 Regeneration; 1 Wanderlust; 17 Forest"),
        new("Grizzly Bears", "Too Many Bears", "4 Grizzly Bears; 3 Timber Wolves; 2 Fungusaur; 2 War Mammoth; 2 Wall of Wood; 3 Giant Growth; 1 Berserk; 1 Regeneration; 2 Stream of Life; 1 Fog; 1 Tranquility; 1 Wooden Sphere; 17 Forest"),
        new("Giant Spider", "Eight Legs Each", "4 Giant Spider; 2 Thicket Basilisk; 1 Cockatrice; 2 Wall of Brambles; 3 Wall of Wood; 2 Llanowar Elves; 2 Web; 1 Lure; 1 Kudzu; 1 Regeneration; 1 Camouflage; 1 Fog; 1 Giant Growth; 1 Meekstone; 17 Forest"),
        new("Craw Wurm", "The Long Way Down", "4 Craw Wurm; 3 Ironroot Treefolk; 2 War Mammoth; 2 Wall of Ice; 3 Llanowar Elves; 2 Wild Growth; 2 Ice Storm; 1 Lure; 1 Berserk; 1 Giant Growth; 1 Regrowth; 1 Dingus Egg; 16 Forest; 1 Taiga"),
        new("Force of Nature", "The Green Tide", "3 Force of Nature; 2 Gaea's Liege; 2 Cockatrice; 2 Ironroot Treefolk; 4 Llanowar Elves; 2 Birds of Paradise; 2 Wild Growth; 1 Living Lands; 2 Giant Growth; 1 Regrowth; 1 Hurricane; 1 Tsunami; 16 Forest; 1 Bayou"),
        // No color
        new("Juggernaut", "Nothing Stops It", "4 Juggernaut; 3 Obsianus Golem; 2 Clockwork Beast; 2 Jade Statue; 2 Icy Manipulator; 2 Black Vise; 1 Rod of Ruin; 1 Ankh of Mishra; 1 Winter Orb; 2 Basalt Monolith; 2 Sol Ring; 1 Mana Vault; 17 Plains"),
        new("Clockwork Beast", "Wound Up", "4 Clockwork Beast; 2 Juggernaut; 2 Obsianus Golem; 2 Jade Statue; 1 Living Wall; 1 The Hive; 2 Copper Tablet; 2 Howling Mine; 1 Library of Leng; 1 Black Vise; 1 Rod of Ruin; 1 Icy Manipulator; 2 Basalt Monolith; 1 Sol Ring; 17 Island"),
        new("Obsianus Golem", "Stone and Glass", "4 Obsianus Golem; 2 Juggernaut; 2 Clockwork Beast; 2 Jade Statue; 2 Living Wall; 2 Gauntlet of Might; 2 Icy Manipulator; 2 Rod of Ruin; 1 Forcefield; 1 Jade Monolith; 2 Basalt Monolith; 1 Sol Ring; 17 Mountain"),
        new("Living Wall", "It Has Eyes", "4 Living Wall; 2 Obsianus Golem; 2 Jade Statue; 2 The Hive; 3 Rod of Ruin; 2 Glasses of Urza; 1 Jayemdae Tome; 1 Nevinyrral's Disk; 1 Howling Mine; 1 Meekstone; 1 Conservator; 2 Basalt Monolith; 1 Celestial Prism; 4 Plains; 4 Island; 3 Swamp; 3 Mountain; 3 Forest"),
        new("Jade Statue", "Things That Stand Still", "4 Jade Statue; 3 Living Wall; 2 Obsianus Golem; 1 Juggernaut; 2 Kormus Bell; 1 Cyclopean Tomb; 2 Icy Manipulator; 2 Rod of Ruin; 1 Jade Monolith; 2 Basalt Monolith; 1 Jayemdae Tome; 1 Soul Net; 1 Conservator; 17 Swamp"),
    ];
}
