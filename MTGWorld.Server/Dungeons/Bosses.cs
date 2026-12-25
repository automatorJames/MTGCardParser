namespace MTGWorld.Server;

/// <summary>A boss's deck once so many sets are out, forty cards written "4 Name; 3 Name", and what it is called.</summary>
public sealed record BossDeck(int From, string DeckName, string Deck);

/// <summary>Who is at the end of a dungeon, by the name the client knows them by too (src/world/dungeons): the life they have beyond that of a creature of their size, and what they play as the sets come out.</summary>
public sealed record Boss(string Kind, string Name, int Body, IReadOnlyList<BossDeck> Decks)
{
    /// <summary>The deck they have with so many sets out: the best they have cards for.</summary>
    public Rival At(int released) => Decks.Last(x => x.From <= released) is var deck ? new Rival(Name, deck.DeckName, deck.Deck) : null;
}

/// <summary>
/// The six at the end of the six kinds of dungeon, the queen of the hive, and the champions of the castles by the color of their lord. Every card in a deck is
/// out by the time the deck is played: by Alpha, Ice Age and Tempest. The queen has none before her own set.
/// </summary>
public static class Bosses
{
    const int IceAge = 6, Tempest = 12, Legions = 28;

    /// <summary>When the hive opens: with the set its queen is in.</summary>
    public const int Stronghold = 13;

    public static readonly IReadOnlyList<Boss> All =
    [
        new("crypt", "Big Agnes", 34,
        [
            new(0, "For Whom", "4 Savannah Lions; 4 White Knight; 3 Mesa Pegasus; 2 Northern Paladin; 4 Serra Angel; 3 Swords to Plowshares; 2 Crusade; 1 Howling Mine; 1 Sol Ring; 16 Plains"),
            new(IceAge, "Change Ringing", "4 White Knight; 4 Order of Leitbur; 3 Order of the White Shield; 4 Serra Angel; 2 Thunder Spirit; 4 Swords to Plowshares; 2 Crusade; 1 Ivory Tower; 16 Plains"),
            new(Tempest, "The Last Peal", "4 Soltari Priest; 4 Soltari Monk; 3 Order of the White Shield; 4 Serra Angel; 2 Avenging Angel; 4 Swords to Plowshares; 3 Crusade; 16 Plains"),
        ]),
        new("library", "Miss Fathom", 32,
        [
            new(0, "Overdue", "4 Merfolk of the Pearl Trident; 3 Lord of Atlantis; 4 Phantom Monster; 4 Air Elemental; 3 Counterspell; 3 Unsummon; 2 Prodigal Sorcerer; 1 Ancestral Recall; 16 Island"),
            new(IceAge, "Silence, Please", "4 Lord of Atlantis; 4 Vodalian Knights; 3 Merfolk of the Pearl Trident; 3 Air Elemental; 2 Mahamoti Djinn; 4 Counterspell; 3 Unsummon; 1 Ancestral Recall; 16 Island"),
            new(Tempest, "The Deep Stacks", "4 Man-o'-War; 4 Wind Drake; 3 Thalakos Seer; 3 Air Elemental; 3 Mahamoti Djinn; 4 Counterspell; 3 Capsize; 16 Island"),
        ]),
        new("catacomb", "Old Tallow", 36,
        [
            new(0, "Both Ends", "4 Black Knight; 4 Drudge Skeletons; 3 Hypnotic Specter; 3 Sengir Vampire; 1 Royal Assassin; 4 Dark Ritual; 3 Terror; 2 Drain Life; 16 Swamp"),
            new(IceAge, "Short Wick", "4 Black Knight; 4 Order of the Ebon Hand; 4 Hypnotic Specter; 3 Sengir Vampire; 1 Royal Assassin; 3 Dark Ritual; 3 Dark Banishing; 2 Drain Life; 16 Swamp"),
            new(Tempest, "Guttering Out", "4 Dauthi Slayer; 4 Dauthi Horror; 4 Hypnotic Specter; 3 Sengir Vampire; 2 Nekrataal; 3 Dark Ritual; 4 Dark Banishing; 16 Swamp"),
        ]),
        new("foundry", "Mother Crucible", 38,
        [
            new(0, "Second Helpings", "4 Goblin Balloon Brigade; 3 Ironclaw Orcs; 3 Juggernaut; 3 Fire Elemental; 2 Shivan Dragon; 4 Lightning Bolt; 3 Fireball; 1 Sol Ring; 1 Mana Vault; 16 Mountain"),
            new(IceAge, "Waste Not", "3 Goblin Hero; 3 Atog; 4 Juggernaut; 2 Triskelion; 2 Shivan Dragon; 4 Lightning Bolt; 3 Incinerate; 2 Fireball; 1 Sol Ring; 16 Mountain"),
            new(Tempest, "Everything in the Pot", "4 Jackal Pup; 4 Mogg Fanatic; 3 Viashino Sandstalker; 3 Juggernaut; 2 Shivan Dragon; 4 Lightning Bolt; 3 Incinerate; 1 Fireball; 16 Mountain"),
        ]),
        new("cellar", "Grandfather Turnip", 40,
        [
            new(0, "Good Keepers", "4 Llanowar Elves; 4 Grizzly Bears; 3 Thicket Basilisk; 3 Giant Spider; 2 Craw Wurm; 2 Force of Nature; 3 Giant Growth; 2 Regrowth; 1 Fastbond; 16 Forest"),
            new(IceAge, "Roots and All", "4 Llanowar Elves; 4 Thallid; 4 Erhnam Djinn; 2 Whirling Dervish; 2 Scryb Sprites; 3 Woolly Mammoths; 2 Force of Nature; 3 Giant Growth; 16 Forest"),
            new(Tempest, "The Whole Bed", "4 Llanowar Elves; 4 River Boa; 4 Erhnam Djinn; 3 Whirling Dervish; 3 Deadly Insect; 2 Verdant Force; 3 Giant Growth; 1 Overrun; 16 Forest"),
        ]),
        new("archive", "Miscellaneous", 38,
        [
            new(0, "Filed Under Sundries", "2 Jade Statue; 2 Copper Tablet; 4 Juggernaut; 3 Clockwork Beast; 4 Obsianus Golem; 2 Living Wall; 2 Rod of Ruin; 2 Jayemdae Tome; 1 Icy Manipulator; 1 Sol Ring; 1 Mana Vault; 8 Plains; 8 Island"),
            new(IceAge, "See Also", "4 Ornithopter; 4 Yotian Soldier; 4 Juggernaut; 4 Su-Chi; 3 Triskelion; 2 Tetravus; 1 Icy Manipulator; 1 Sol Ring; 1 Jayemdae Tome; 4 Mishra's Factory; 12 Island"),
            new(Tempest, "Lost Property", "4 Yotian Soldier; 4 Juggernaut; 4 Su-Chi; 3 Triskelion; 2 Tetravus; 2 Phyrexian War Beast; 2 Cursed Scroll; 1 Icy Manipulator; 1 Sol Ring; 1 Jayemdae Tome; 4 Mishra's Factory; 12 Island"),
        ]),
        new("hive", "Her Majesty the Sliver Queen", 40,
        [
            new(Stronghold, "The Royal We", "1 Sliver Queen; 4 Muscle Sliver; 4 Winged Sliver; 4 Metallic Sliver; 3 Crystalline Sliver; 3 Talon Sliver; 2 Spined Sliver; 2 Victual Sliver; 4 City of Brass; 4 Gemstone Mine; 2 Reflecting Pool; 3 Forest; 3 Island; 1 Plains"),
            new(Legions, "Our Whole Family", "2 Sliver Queen; 4 Muscle Sliver; 4 Winged Sliver; 4 Crystalline Sliver; 3 Blade Sliver; 2 Synapse Sliver; 2 Brood Sliver; 2 Magma Sliver; 4 City of Brass; 4 Gemstone Mine; 2 Reflecting Pool; 3 Forest; 3 Island; 1 Plains"),
        ]),
        new("castle0", "Dame Prudence Upright", 28,
        [
            new(0, "By the Book", "4 Savannah Lions; 4 White Knight; 4 Benalish Hero; 4 Pearled Unicorn; 2 Serra Angel; 2 Swords to Plowshares; 2 Crusade; 2 Holy Strength; 16 Plains"),
            new(IceAge, "By the Later Edition", "4 White Knight; 4 Order of Leitbur; 4 Icatian Javelineers; 3 Pearled Unicorn; 3 Serra Angel; 3 Swords to Plowshares; 3 Crusade; 16 Plains"),
        ]),
        new("castle1", "Admiral Puddle", 28,
        [
            new(0, "Man Overboard", "4 Merfolk of the Pearl Trident; 3 Lord of Atlantis; 3 Prodigal Sorcerer; 3 Phantom Monster; 2 Sea Serpent; 2 Water Elemental; 3 Unsummon; 2 Counterspell; 2 Psychic Venom; 16 Island"),
            new(IceAge, "All Hands", "4 Merfolk of the Pearl Trident; 4 Lord of Atlantis; 4 Vodalian Knights; 3 Prodigal Sorcerer; 3 Phantom Monster; 3 Unsummon; 3 Counterspell; 16 Island"),
        ]),
        new("castle2", "Sir Mortimer the Late", 28,
        [
            new(0, "Fashionably", "4 Drudge Skeletons; 4 Scathe Zombies; 2 Zombie Master; 3 Black Knight; 2 Sengir Vampire; 2 Terror; 2 Raise Dead; 3 Unholy Strength; 2 Dark Ritual; 16 Swamp"),
            new(IceAge, "Better Never", "4 Drudge Skeletons; 4 Order of the Ebon Hand; 4 Black Knight; 2 Zombie Master; 3 Sengir Vampire; 3 Dark Banishing; 2 Unholy Strength; 2 Dark Ritual; 16 Swamp"),
        ]),
        new("castle3", "Captain Kaboom\u2019s Nephew", 28,
        [
            new(0, "Do Not Touch", "4 Mons's Goblin Raiders; 3 Goblin King; 4 Goblin Balloon Brigade; 3 Gray Ogre; 2 Hill Giant; 4 Lightning Bolt; 2 Fireball; 2 Shatter; 16 Mountain"),
            new(IceAge, "Touched It", "4 Goblins of the Flarg; 4 Goblin King; 4 Goblin Balloon Brigade; 3 Goblin Hero; 2 Hill Giant; 4 Lightning Bolt; 3 Incinerate; 16 Mountain"),
        ]),
        new("castle4", "Lady Bramblewick", 28,
        [
            new(0, "Mind the Moss", "4 Llanowar Elves; 4 Grizzly Bears; 3 Elvish Archers; 4 Scryb Sprites; 3 Giant Spider; 2 Craw Wurm; 4 Giant Growth; 16 Forest"),
            new(IceAge, "Mind It More", "4 Llanowar Elves; 4 Scryb Sprites; 4 Elvish Archers; 3 Whirling Dervish; 3 Erhnam Djinn; 2 Craw Wurm; 4 Giant Growth; 16 Forest"),
        ]),
    ];

    public static Boss Of(string kind, bool castle, int land) => All.FirstOrDefault(x => x.Kind == (castle ? $"castle{land}" : kind));
    public static Boss Named(string name) => All.FirstOrDefault(x => x.Name == name);
}
