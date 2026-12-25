using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>A creature of Alpha or Beta that roams the overworld, and the deck it plays, which is built about its own card.</summary>
public sealed class Rival(string name, string deckName, string cards)
{
    public string Name => name;
    public string DeckName => deckName;
    public IReadOnlyList<DeckEntry> Deck { get; } = [.. cards.Split("; ").Select(x => new DeckEntry(x[(x.IndexOf(' ') + 1)..], int.Parse(x[..x.IndexOf(' ')])))];
}

/// <summary>
/// The decks of the mobs: forty cards each, from any set, old ones first. Who roams where, how strong each is and how
/// it looks is the client's (src/world/mobs.ts), which goes by the same names. Guards and ambushers play the deck of
/// one of these.
/// </summary>
public static class Rivals
{
    public static readonly IReadOnlyList<Rival> All =
    [
        // White
        new("Savannah Lions", "Pride of the Plains", "4 Savannah Lions; 3 Whitemane Lion; 3 Leonin Skyhunter; 2 Ajani's Pridemate; 2 Leonin Den-Guard; 1 Leonin Shikari; 2 Skyhunter Patrol; 1 Raksha Golden Cub; 1 Jareth, Leonine Titan; 1 Leonin Scimitar; 2 Pacifism; 1 Glorious Anthem; 17 Plains"),
        new("Pearled Unicorn", "The Quiet Herd", "4 Pearled Unicorn; 3 Mesa Unicorn; 3 Capashen Unicorn; 2 Ronom Unicorn; 2 Benevolent Unicorn; 2 Loyal Unicorn; 1 Celestial Unicorn; 1 Revered Unicorn; 1 Regal Unicorn; 2 Healing Salve; 2 Pacifism; 17 Plains"),
        new("White Knight", "The Order of the White Star", "4 White Knight; 2 Order of Leitbur; 2 Silver Knight; 2 Knight of Meadowgrain; 2 Benalish Cavalry; 1 Knight Exemplar; 1 Paladin en-Vec; 2 Cavalier of Dawn; 2 Crusade; 2 Swords to Plowshares; 1 Holy Strength; 2 Order of the White Shield; 17 Plains"),
        new("Personal Incarnation", "The Suffering Avatar", "3 Personal Incarnation; 2 Pariah; 1 Wrath of God; 1 Worship; 2 Martyrs of Korlis; 2 Veteran Bodyguard; 1 Reverse Damage; 1 Healing Salve; 2 Samite Healer; 3 Swords to Plowshares; 2 Wall of Swords; 2 Serra Angel; 1 Jade Monolith; 17 Plains"),
        new("Serra Angel", "Wings of Serra", "4 Serra Angel; 1 Archangel; 2 Angel of Mercy; 1 Exalted Angel; 1 Akroma, Angel of Wrath; 2 Serra Avenger; 3 Angelic Wall; 1 Serra's Embrace; 2 Swords to Plowshares; 1 Pacifism; 1 Wrath of God; 2 Marble Diamond; 1 Glorious Anthem; 1 Angelic Page; 17 Plains"),
        // Blue
        new("Prodigal Sorcerer", "One Point at a Time", "4 Prodigal Sorcerer; 3 Zuran Spellcaster; 2 Rootwater Hunter; 1 Suq'Ata Firewalker; 1 Pirate Ship; 2 Hermetic Study; 2 Curiosity; 1 Horseshoe Crab; 2 Counterspell; 2 Unsummon; 1 Power Sink; 2 Wall of Air; 17 Island"),
        new("Lord of Atlantis", "The Drowned Court", "3 Lord of Atlantis; 4 Merfolk of the Pearl Trident; 3 Vodalian Soldiers; 2 Merfolk Looter; 1 Master of the Pearl Trident; 1 Merrow Reejerey; 2 Coral Merfolk; 2 Phantasmal Terrain; 2 Unsummon; 1 Counterspell; 2 Tidal Warrior; 17 Island"),
        new("Vesuvan Doppelganger", "Anyone but Myself", "3 Vesuvan Doppelganger; 3 Clone; 1 Sakashima the Impostor; 1 Phantasmal Image; 2 Control Magic; 1 Persuasion; 2 Air Elemental; 3 Merfolk Looter; 2 Wall of Air; 2 Unsummon; 2 Counterspell; 1 Mahamoti Djinn; 17 Island"),
        new("Air Elemental", "High Weather", "4 Air Elemental; 3 Wind Drake; 3 Cloud Elemental; 2 Wall of Air; 2 Phantom Monster; 1 Serendib Efreet; 1 Mulldrifter; 1 Cloud Spirit; 1 Air Servant; 1 Favorable Winds; 2 Unsummon; 2 Counterspell; 17 Island"),
        new("Mahamoti Djinn", "Three Wishes", "4 Mahamoti Djinn; 3 Serendib Efreet; 1 Serendib Djinn; 1 Zanam Djinn; 1 Waterspout Djinn; 1 Djinn of the Lamp; 3 Counterspell; 1 Mana Leak; 2 Unsummon; 1 Control Magic; 2 Fellwar Stone; 2 Wall of Air; 1 Inspiration; 17 Island"),
        // Black
        new("Royal Assassin", "A Quiet Word", "3 Royal Assassin; 2 Icy Manipulator; 2 Nettling Imp; 2 Norritt; 3 Terror; 2 Dark Banishing; 2 Drudge Skeletons; 2 Black Knight; 1 Nekrataal; 1 Paralyze; 1 Rathi Assassin; 2 Bog Wraith; 17 Swamp"),
        new("Hypnotic Specter", "Empty Hands", "4 Hypnotic Specter; 2 Abyssal Specter; 1 Silent Specter; 1 Hollow Specter; 2 Dark Ritual; 3 Hymn to Tourach; 2 Mind Rot; 1 Megrim; 1 The Rack; 2 Ravenous Rats; 2 Terror; 2 Black Knight; 17 Swamp"),
        new("Sengir Vampire", "The Baron's Guests", "4 Sengir Vampire; 2 Vampire Bats; 1 Baron Sengir; 2 Vampire Nighthawk; 1 Krovikan Vampire; 2 Child of Night; 2 Barony Vampire; 2 Drain Life; 3 Terror; 2 Dark Ritual; 1 Vampiric Link; 1 Unholy Strength; 17 Swamp"),
        new("Nightmare", "Twenty Swamps", "3 Nightmare; 2 Corrupt; 2 Tendrils of Corruption; 1 Korlash, Heir to Blackblade; 2 Drain Life; 2 Terror; 2 Drudge Skeletons; 2 Frozen Shade; 2 Squelching Leeches; 1 Crypt Ghast; 1 Bog Wraith; 20 Swamp"),
        new("Lord of the Pit", "What the Pit Is Owed", "3 Lord of the Pit; 1 Breeding Pit; 3 Sengir Autocrat; 2 Reassembling Skeleton; 3 Dark Ritual; 1 Grinning Demon; 2 Juzám Djinn; 1 Minion of Leshrac; 3 Terror; 1 Drain Life; 2 Hypnotic Specter; 1 Animate Dead; 17 Swamp"),
        // Red
        new("Goblin Balloon Brigade", "What Goes Up", "4 Goblin Balloon Brigade; 2 Goblin Sky Raider; 2 Goblin Glider; 2 Goblin Grenade; 3 Mogg Fanatic; 2 Raging Goblin; 1 Goblin Chirurgeon; 1 Flying Carpet; 1 Goblin Kites; 2 Shock; 3 Mons's Goblin Raiders; 17 Mountain"),
        new("Goblin King", "The Goblin Court", "3 Goblin King; 3 Mons's Goblin Raiders; 2 Goblin Matron; 2 Mogg Fanatic; 1 Goblin Piledriver; 2 Mogg War Marshal; 1 Goblin Warchief; 1 Siege-Gang Commander; 3 Lightning Bolt; 2 Goblin Grenade; 2 Goblin Digging Team; 1 Goblin War Drums; 17 Mountain"),
        new("Hurloon Minotaur", "The Hurloon Herd", "4 Hurloon Minotaur; 2 Hurloon Shaman; 3 Anaba Shaman; 2 Anaba Bodyguard; 1 Anaba Spirit Crafter; 2 Talruum Minotaur; 1 Rageblood Shaman; 2 Kragma Butcher; 1 Didgeridoo; 3 Lightning Bolt; 1 Fireball; 1 Tahngarth, Talruum Hero; 17 Mountain"),
        new("Two-Headed Giant of Foriys", "Two Heads Are Better", "2 Two-Headed Giant of Foriys; 4 Hill Giant; 3 Stone Giant; 1 Hamletback Goliath; 1 Thundercloud Shaman; 1 Frost Giant; 1 Sunrise Sovereign; 2 Fling; 3 Lightning Bolt; 1 Fireball; 2 Fire Diamond; 2 Mogg Fanatic; 17 Mountain"),
        new("Shivan Dragon", "The Fires of Shiv", "4 Shivan Dragon; 4 Dragon Whelp; 2 Furnace Whelp; 1 Volcanic Dragon; 1 Two-Headed Dragon; 1 Dragon Egg; 1 Crucible of Fire; 2 Fire Diamond; 4 Lightning Bolt; 3 Fireball; 17 Mountain"),
        // Green
        new("Llanowar Elves", "The Kindred of Llanowar", "4 Llanowar Elves; 3 Fyndhorn Elves; 3 Elvish Archers; 1 Elvish Champion; 1 Elvish Archdruid; 1 Timberwatch Elf; 2 Wood Elves; 2 Elvish Warrior; 1 Priest of Titania; 1 Wellwisher; 1 Overrun; 3 Giant Growth; 17 Forest"),
        new("Grizzly Bears", "Too Many Bears", "4 Grizzly Bears; 3 Balduvian Bears; 2 Runeclaw Bear; 2 Werebear; 1 Ayula, Queen Among Bears; 2 Ashcoat Bear; 2 Striped Bears; 1 Razorclaw Bear; 1 Bearscape; 1 Grizzly Fate; 1 Bear Umbra; 3 Giant Growth; 17 Forest"),
        new("Giant Spider", "Eight Legs Each", "4 Giant Spider; 2 Sentinel Spider; 2 Penumbra Spider; 1 Silklash Spider; 3 Deadly Recluse; 2 Canopy Spider; 1 Ishkanah, Grafwidow; 2 Hurricane; 1 Web; 1 Spidersilk Armor; 2 Giant Growth; 2 Llanowar Elves; 17 Forest"),
        new("Craw Wurm", "The Long Way Down", "4 Craw Wurm; 1 Yavimaya Wurm; 2 Spined Wurm; 1 Arrogant Wurm; 1 Argothian Wurm; 1 Symbiotic Wurm; 1 Engulfing Slagwurm; 1 Roar of the Wurm; 3 Llanowar Elves; 2 Wild Growth; 2 Rampant Growth; 2 Giant Growth; 1 Hurricane; 1 Giant Spider; 17 Forest"),
        new("Force of Nature", "The Green Tide", "4 Force of Nature; 1 Verdant Force; 1 Silvos, Rogue Elemental; 1 Cloudthresher; 1 Thorn Elemental; 4 Llanowar Elves; 2 Fyndhorn Elves; 2 Wild Growth; 2 Rampant Growth; 1 Natural Order; 3 Giant Spider; 1 Hurricane; 17 Forest"),
        // No color
        new("Juggernaut", "Nothing Stops It", "4 Juggernaut; 4 Su-Chi; 1 Phyrexian Juggernaut; 3 Galvanic Juggernaut; 1 Darksteel Juggernaut; 2 Triskelion; 2 Icy Manipulator; 2 Bottle Gnomes; 2 Mind Stone; 2 Fellwar Stone; 13 Wastes; 4 Mishra's Factory"),
        new("Clockwork Beast", "Wound Up", "3 Clockwork Beast; 2 Clockwork Avian; 2 Clockwork Steed; 1 Clockwork Swarm; 2 Clockwork Beetle; 2 Clockwork Condor; 1 Clockwork Dragon; 1 Clockwork Hydra; 2 Clockwork Vorrac; 2 Energy Chamber; 2 Mind Stone; 1 Coretapper; 1 Power Conduit; 1 Fellwar Stone; 17 Wastes"),
        new("Obsianus Golem", "Stone and Glass", "4 Obsianus Golem; 2 Stone Golem; 2 Razor Golem; 1 Lodestone Golem; 1 Precursor Golem; 1 Karn, Silver Golem; 2 Clay Statue; 2 Iron Golem; 1 Colossus of Sardia; 1 Golem Foundry; 2 Bottle Gnomes; 2 Mind Stone; 2 Icy Manipulator; 17 Wastes"),
        new("Living Wall", "It Has Eyes", "4 Living Wall; 3 Wall of Spears; 2 Walking Wall; 2 Steel Wall; 2 Dancing Scimitar; 2 Phyrexian Hulk; 1 Triskelion; 1 Millstone; 1 The Hive; 1 Icy Manipulator; 2 Rod of Ruin; 2 Fellwar Stone; 17 Wastes"),
        new("Jade Statue", "Things That Stand Still", "4 Jade Statue; 3 Clay Statue; 1 Xanthic Statue; 3 Guardian Idol; 3 Chimeric Idol; 1 Chimeric Staff; 2 Stone Golem; 1 Rod of Ruin; 2 Icy Manipulator; 2 Mind Stone; 1 Jade Monolith; 13 Wastes; 2 Mishra's Factory; 2 Stalking Stones"),
    ];

    static readonly Dictionary<string, Rival> ByName = All.ToDictionary(x => x.Name);
    public static Rival Of(string name) => ByName.GetValueOrDefault(name ?? "");
}

/// <summary>What a duel is played for: a card out of each deck. <see cref="Yours"/> is null for a player whose deck has none of their cards.</summary>
public sealed record AnteView(int Id, string Rival, string DeckName, string Yours, string Theirs);

public static class Ante
{
    /// <summary>
    /// A card of a deck at random, each copy as likely as the next. Basic lands are left out, since they cost nothing and
    /// would be no stake, unless there is nothing else.
    /// </summary>
    public static string Draw(Random chance, IReadOnlyList<DeckEntry> deck)
    {
        var stakes = deck.Where(x => !Starters.IsFree(x.Name)).ToList();
        if (stakes.Count == 0)
            stakes = [.. deck];
        var at = chance.Next(Math.Max(1, stakes.Sum(x => x.Count)));
        return stakes.FirstOrDefault(x => (at -= x.Count) < 0)?.Name;
    }
}
