namespace MTGWorld.Server;

/// <summary>
/// What some creatures are like at the table, by the creature whose deck they play. The salty may take a lost duel, or a won one, out on
/// a card of the player's; the sharp-eyed may notice a fake. Both are shown over them beforehand.
/// </summary>
public static class Tempers
{
    public static readonly IReadOnlySet<string> Salty = new HashSet<string>
    {
        "Goblin King", "Goblin Balloon Brigade", "Hurloon Minotaur", "Two-Headed Giant of Foriys", "Lord of the Pit", "Shivan Dragon", "Kird Ape", "Juzám Djinn", "Atog", "Uncle Istvan",
        "Ball Lightning", "Orgg", "Karplusan Yeti", "Knight of Stromgald", "Anaba Shaman", "Baron Sengir", "Balduvian Horde", "Gargantuan Gorilla", "Brushwagg", "Frenetic Efreet",
        "Uktabi Orangutan", "Maraxus of Keld", "Kezzerdrix", "Mogg Fanatic", "Crovax the Cursed", "Spitting Hydra", "Carnophage", "Goblin Lackey", "Deranged Hermit", "Covetous Dragon",
        "Squee, Goblin Nabob", "Volrath the Fallen", "Lesser Gargadon", "Tsabo Tavoc", "Flametongue Kavu", "Goblin Legionnaire", "Kamahl, Pit Fighter", "Wild Mongrel", "Faceless Butcher",
        "Anger", "Blistering Firecat", "Phage the Untouchable", "Clickslither", "Scornful Egotist",
    };

    public static readonly IReadOnlySet<string> Sharp = new HashSet<string>
    {
        "White Knight", "Serra Angel", "Prodigal Sorcerer", "Royal Assassin", "Giant Spider", "Living Wall", "Ali from Cairo", "Triskelion", "Nicol Bolas", "Jedit Ojanen", "Preacher",
        "Order of Leitbur", "Order of the Ebon Hand", "Trade Caravan", "Spirit of the Night", "Archangel", "Gallowbraid", "Ophidian", "Selenia, Dark Angel", "Ertai, Wizard Adept", "Paladin en-Vec",
        "Karn, Silver Golem", "Mother of Runes", "Goblin Welder", "Academy Rector", "Thieving Magpie", "Cho-Manno, Revolutionary", "Cateran Overlord", "Lin Sivvi, Defiant Hero", "Avatar of Woe",
        "Blind Seer", "Meddling Mage", "Spectral Lynx", "Lieutenant Kirtar", "Catapult Master", "Ixidor, Reality Sculptor", "Akroma, Angel of Wrath",
    };

    /// <summary>How often a salty one takes it out on a card: when they have lost, and when they have won.</summary>
    public const double Sore = 0.45, Smug = 0.15;

    /// <summary>What they leave on it, by the color of most of their lands (<see cref="Starters.Basics"/>), and in how bad a state: points of wear.</summary>
    static readonly string[] Marks = ["crease", "ring", "crease", "scorch", "bite"];
    public static string Mark(Rival rival) => Marks[Math.Max(0, Array.IndexOf(Starters.Basics, rival?.Deck.Where(x => Starters.Basics.Contains(x.Name)).MaxBy(x => x.Count)?.Name))];
    public const int Least = 10, Most = 22;
}
