namespace MTGWorld.Server;

/// <summary>
/// What some creatures are like at the table, by the creature whose deck they play. The salty, of whom there are few, may take a lost duel, or a won one, out on
/// a card of the player's; the sharp-eyed may notice a fake. Both are shown over them beforehand.
/// </summary>
public static class Tempers
{
    public static readonly IReadOnlySet<string> Salty = new HashSet<string>
    {
        "Goblin King", "Juzám Djinn", "Uncle Istvan", "Orgg", "Balduvian Horde", "Uktabi Orangutan", "Mogg Fanatic", "Crovax the Cursed", "Deranged Hermit", "Volrath the Fallen",
        "Flametongue Kavu", "Kamahl, Pit Fighter", "Phage the Untouchable", "Scornful Egotist",
        "Memnarch",
        "Heartless Hidetsugu",
        "Borborygmos", "Rakdos the Defiler",
        "Akroma, Angel of Fury",
        "Countryside Crusher", "Demigod of Revenge",
        "Malfegor",
        "Vengevine",
        "Inferno Titan", "Vorinclex, Voice of Hunger",
        "Vexing Devil",
        "Nefarox, Overlord of Grixis", "Ruric Thar, the Unbowed",
        "Stormbreath Dragon",
        "Ob Nixilis, Unshackled", "Zurgo Helmsmasher",
        "Reality Smasher",
        "Bristling Hydra",
        "Glorybringer",
        "Vona, Butcher of Magan",
        "Judith, the Scourge Diva", "God-Eternal Bontu",
        "Gingerbrute", "Heliod, Sun-Crowned", "Kaervek, the Spiteful",
        "Moraug, Fury of Akoum", "The Tarrasque",
        "Bloodthirsty Adversary",
        "Ziatora, the Incinerator",
        "Haughty Djinn", "Mishra, Tamer of Mak Fawa",
        "Orcish Bowmasters", "The Goose Mother", "The Mycotyrant",
        "Massacre Girl, Known Killer",
        "Phlage, Titan of Fire's Fury", "Ygra, Eater of All", "Screaming Nemesis",
        "The Speed Demon",
        "Tonberry", "Cosmogoyf", "Taxi Driver", "Spinerock Tyrant", "Rock Soldiers", "Head of the Hunt",
    };

    public static readonly IReadOnlySet<string> Sharp = new HashSet<string>
    {
        "White Knight", "Serra Angel", "Prodigal Sorcerer", "Royal Assassin", "Giant Spider", "Living Wall", "Ali from Cairo", "Triskelion", "Nicol Bolas", "Jedit Ojanen", "Preacher",
        "Order of Leitbur", "Order of the Ebon Hand", "Trade Caravan", "Spirit of the Night", "Archangel", "Gallowbraid", "Ophidian", "Selenia, Dark Angel", "Ertai, Wizard Adept", "Paladin en-Vec",
        "Karn, Silver Golem", "Mother of Runes", "Goblin Welder", "Academy Rector", "Thieving Magpie", "Cho-Manno, Revolutionary", "Cateran Overlord", "Lin Sivvi, Defiant Hero", "Avatar of Woe",
        "Blind Seer", "Meddling Mage", "Spectral Lynx", "Lieutenant Kirtar", "Catapult Master", "Ixidor, Reality Sculptor", "Akroma, Angel of Wrath",
        "Leonin Abunas", "Platinum Angel", "Trinket Mage", "Eternal Witness",
        "Meloku the Clouded Mirror", "Sakura-Tribe Elder", "Ninja of the Deep Hours", "Kataki, War's Wage",
        "Dark Confidant", "Szadek, Lord of Secrets", "Teysa, Orzhov Scion", "Grand Arbiter Augustin IV", "Isperia the Inscrutable",
        "Teferi, Mage of Zhalfir", "Mangara of Corondor", "Venser, Shaper Savant", "Oriss, Samite Guardian",
        "Goldmeadow Harrier", "Vendilion Clique", "Maralen of the Mornsong", "Oona, Queen of the Fae", "Swans of Bryn Argoll",
        "Ethersworn Canonist", "Knight of the Reliquary", "Master Transmuter", "Qasali Pridemage",
        "Baneslayer Angel", "Stoneforge Mystic", "Kozilek, Butcher of Truth", "Wall of Omens",
        "Sun Titan", "Steel Hellkite", "Consecrated Sphinx", "Elesh Norn, Grand Cenobite", "Jin-Gitaxias, Core Augur",
        "Grand Abolisher", "Bloodlord of Vaasgoth", "Snapcaster Mage", "Creepy Doll", "Thalia, Guardian of Thraben", "Griselbrand",
        "Sublime Archangel", "Krenko, Mob Boss", "Niv-Mizzet, Dracogenius", "Obzedat, Ghost Council", "Duskmantle Seer", "Blood Baron of Vizkopa",
        "Tidebinder Mage", "Thassa, God of the Sea", "Gray Merchant of Asphodel", "Pain Seer", "Keranos, God of Storms",
        "Mantis Rider", "Monastery Mentor", "Dragonlord Ojutai", "Dragonlord Silumgar",
        "Jace, Vryn's Prodigy", "Nissa, Vastwood Seer", "Thought-Knot Seer", "Kozilek, the Great Distortion",
        "Tireless Tracker", "Thraben Inspector", "Thalia, Heretic Cathar",
        "Rashmi, Eternities Crafter", "Padeem, Consul of Innovation", "Sram, Senior Edificer",
        "Hapatra, Vizier of Poisons", "Angel of Sanctions", "Ramunap Excavator",
        "Kopala, Warden of Waves", "Elenda, the Dusk Rose", "Lyra Dawnbringer", "Sai, Master Thopterist", "Nicol Bolas, the Ravager",
        "Aurelia, Exemplar of Justice", "Thief of Sanity", "Lavinia, Azorius Renegade", "Seraph of the Scales", "God-Eternal Kefnet", "Yawgmoth, Thran Physician", "Urza, Lord High Artificer", "Golos, Tireless Pilgrim",
        "Emry, Lurker of the Loch", "Thassa's Oracle", "Lurrus of the Dream-Den", "Barrin, Tolarian Archmage",
        "Goldspan Dragon", "Elite Spellbinder", "Quintorius, Field Historian", "Zimone, Quandrix Prodigy", "Ragavan, Nimble Pilferer", "Xanathar, Guild Kingpin",
        "Triskaidekaphile", "Cemetery Gatekeeper", "Halana and Alena, Partners",
        "Satoru Umezawa", "Falco Spara, Pactweaver", "Lord Xander, the Collector",
        "Sheoldred, the Apocalypse", "Urza, Prince of Kroog", "Unctus, Grand Metatect", "Thalia and The Gitrog Monster", "Faerie Mastermind",
        "Rangers of Ithilien", "Talion, the Kindly Lord", "Amalia Benavides Aguirre",
        "Alquist Proft, Master Sleuth",
        "Tinybones, the Pickpocket", "Nadu, Winged Wisdom", "Maha, Its Feathers Night", "The Wandering Rescuer", "Bloodthirsty Conqueror",
        "Ketramose, the New Dawn", "Shiko, Paragon of the Way", "Teval, Arbiter of Virtue",
        "Quantum Riddler", "Flying Octobot", "Raven Eagle", "Maralen, Fae Ascendant", "Triceraton Commander", "Utrom Scientists", "Lorehold, the Historian", "Quandrix, the Proof", "Silverquill, the Disputant", "Iron Hills Blacksmith", "Codie, Ravenous Codex",
    };

    /// <summary>How often a salty one takes it out on a card: when they have lost, and when they have won. It is to be rare; what wears a card is being played (<see cref="Condition"/>).</summary>
    public const double Sore = 0.2, Smug = 0.05;

    /// <summary>What they leave on it, by the color of most of their lands (<see cref="Starters.Basics"/>), and in how bad a state: points of wear.</summary>
    static readonly string[] Marks = ["crease", "ring", "crease", "scorch", "bite"];
    public static string Mark(Rival rival) => Marks[Math.Max(0, Array.IndexOf(Starters.Basics, rival?.Deck.Where(x => Starters.Basics.Contains(x.Name)).MaxBy(x => x.Count)?.Name))];
    public const int Least = 10, Most = 22;
}
