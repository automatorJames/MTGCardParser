using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 044: spells that search a library, look at or reveal its top cards, bring back cards from a graveyard, flicker permanents, or look into a hand.</summary>
public sealed class Parcel044Tests : CardPlay
{
    /// <summary>What each choice of a game offered, and how often its libraries were put in order by the play itself.</summary>
    sealed class Notes
    {
        public List<(int Player, string Prompt, string Offer)> Asked { get; } = [];
        public int[] Stacked { get; } = [0, 0];
        public string Named { get; set; }
    }

    /// <summary>Answers as another does, notes what was offered, and names the card it was told to name.</summary>
    sealed class Noting(IDecisionMaker by, Notes notes) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
                notes.Asked.Add((targets.Player.Value, targets.Prompt, $"{string.Join(",", targets.Candidates.Select(x => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value).Card.Name).Distinct().Order(StringComparer.Ordinal))} ≤{targets.Max}"));
            else
                notes.Asked.Add((decision.Player.Value, decision.Prompt, decision is ChooseOne one ? string.Join(",", one.Options) : ""));
            return decision is ChooseOne { AnyName: not null } && notes.Named is { } name ? new DecisionResponse(Text: name) : by.Decide(state, decision);
        }
    }

    static readonly ConditionalWeakTable<Game, Notes> _notes = [];

    static Game Open(Do first = null, Do second = null, string names = null)
    {
        (first, second) = (first ?? new Do(), second ?? new Do());
        var notes = new Notes { Named = names };
        var game = Start(new Noting(first, notes), new Noting(second, notes));
        _agents.Remove(game);
        _agents.Add(game, [first, second]);
        _notes.Add(game, notes);
        return game;
    }

    static Notes NotesOf(Game game) => _notes.GetValue(game, _ => new Notes());

    /// <summary>What the choices with this prompt offered and to whom: "0: Forest,Island ≤2".</summary>
    static string Offers(Game game, string prompt = "Search") =>
        string.Join(" / ", NotesOf(game).Asked.Where(x => x.Prompt.Contains(prompt, StringComparison.OrdinalIgnoreCase)).Select(x => $"{x.Player}: {x.Offer}"));

    static string Prompts(Game game) => string.Join(" / ", NotesOf(game).Asked.Select(x => $"{x.Player} {x.Prompt} [{x.Offer}]"));

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, Do wants, PlayerId? who = null)
    {
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = new Noting(wants, NotesOf(game));
        _agents.GetValue(game, _ => [])[at] = wants;
    }

    /// <summary>"Elk 2/2 {G}" or "Elk 2/2 Minotaur,Elf {R} Flying" is a creature, "Relic:Artifact/Vehicle {2}" a card of those types and subtypes; anything else a card of the corpus.</summary>
    static CardDefinition Any(string what)
    {
        var words = what.Split(' ');
        if (words.Length > 2 && words[1].Split('/') is [var power, var toughness] && int.TryParse(power, out var p))
        {
            var typed = words[2][0] != '{';
            return Creature(words[0], p, int.Parse(toughness), cost: words[typed ? 3 : 2]) with { Subtypes = [.. (typed ? words[2] : words[0]).Split(',')], Keywords = [.. words.Skip(typed ? 4 : 3)] };
        }
        if (words.Length == 2 && words[0].Split(':') is [var name, var line])
        {
            var halves = line.Split('/');
            var types = halves[0].Split(',').ToList();
            var legendary = types.Remove("Legendary");
            return Thing(name.Replace('_', ' '), words[1], [.. types]) with
            {
                Supertypes = legendary ? ["Legendary"] : [], Subtypes = halves.Length > 1 ? [.. halves[1].Split(',')] : [],
                Power = types.Contains("Creature") ? 2 : null, Toughness = types.Contains("Creature") ? 2 : null, Loyalty = types.Contains("Planeswalker") ? 4 : null,
            };
        }
        return Named(what);
    }

    /// <summary>Such a card in some zone; a land put onto the battlefield is tapped, so that it pays for nothing.</summary>
    static ObjectId Add(Game game, string what, PlayerId? of = null, Zone zone = Zone.Battlefield)
    {
        var id = Put(game, Any(what), of ?? P0, zone);
        if (zone == Zone.Battlefield && game.State.Object(id).Card.IsLand)
            game.Emit(new Tapped(id));
        return id;
    }

    static ObjectId[] Adds(Game game, string cards, PlayerId? of = null, Zone zone = Zone.Battlefield) => [.. cards.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x => Add(game, x, of, zone))];

    static ObjectId[] Stock(Game game, string cards, PlayerId? of = null) => Adds(game, cards, of, Zone.Library);

    /// <summary>Puts these on top of a library, the first of them topmost.</summary>
    static ObjectId[] Stack(Game game, string cards, PlayerId? of = null)
    {
        var who = of ?? P0;
        var ids = Stock(game, cards, who);
        game.Emit(new LibraryShuffled(who, [.. ids, .. game.State.Player(who).Library.Except(ids)]));
        NotesOf(game).Stacked[who.Value]++;
        return ids;
    }

    /// <summary>How often each library was shuffled.</summary>
    static string Shuffles(Game game) => string.Join(":", new[] { P0, P1 }.Select(x => game.Log.OfType<LibraryShuffled>().Count(y => y.Player == x) - NotesOf(game).Stacked[x.Value]));

    static HashSet<ObjectId> Shown(Game game) => [.. game.Log.OfType<Revealed>().Where(x => x.To is null).SelectMany(x => x.Objects)];

    /// <summary>What left a library and where it is now: "Shown Island" a card in a hand that everyone has seen, "Hand Island" one nobody has, "Tapped Forest" on the battlefield.</summary>
    static string Fetched(Game game, Zone from = Zone.Library)
    {
        var shown = Shown(game);
        return string.Join(",", game.Log.OfType<ZoneMoved>().Where(x => x.From == from).Select(x => game.State.Object(x.Object)).DistinctBy(x => x.Id).Where(x => x.Zone != from)
            .Select(x => $"{(x.Zone == Zone.Hand && shown.Contains(x.Id) ? "Shown" : x.Zone == Zone.Battlefield ? x.Tapped ? "Tapped" : "Untapped" : x.Zone)} {x.Card.Name}{(x.Controller == P1 ? "'" : "")}")
            .Order(StringComparer.Ordinal));
    }

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string Sorted(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name).Order(StringComparer.Ordinal));

    static string OnTop(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string AtBottom(Game game, int count, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Library.TakeLast(count));

    static string InHand(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Hand);

    static string Grave(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Graveyard);

    static string Exiled(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Exile);

    static string Board(Game game, PlayerId? of = null) => Sorted(game, game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Id));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id) + (x.Tapped ? " tapped" : "")).Order(StringComparer.Ordinal));

    /// <summary>The zones an object has been moved to since it was first put down: "Exile,Battlefield".</summary>
    static string Path(Game game, ObjectId id) => string.Join(",", game.Log.OfType<ZoneMoved>().Where(x => x.Object == id && x.From != Zone.Hand).Select(x => x.To));

    static void Give(Game game, ObjectId id, PlayerId to)
    {
        game.Emit(new ControlChanged(id, to));
        Settle(game);
    }

    /// <summary>Leaves this many cards in a library.</summary>
    static void Deplete(Game game, int left = 0, PlayerId? of = null)
    {
        foreach (var id in game.State.Player(of ?? P0).Library.Skip(left).ToList()) game.MoveToZone(id, Zone.Exile);
    }

    /// <summary>The next turn, as the engine plays it up to this step.</summary>
    static void Turn(Game game, PlayerId whose, Step upTo = Step.Main1)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PoolEmptied(P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        foreach (var step in new[] { Step.Untap, Step.Upkeep, Step.Draw, Step.Main1 }.Where(x => x <= upTo)) Combat(game, step, []);
    }

    static CastSpell Way(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        return game.LegalActions(who).OfType<CastSpell>().FirstOrDefault(x => x.Card == card
            && (way switch { null => x.Alternative == -1, "back" => x.Alternative == Game.BackFaceCast, _ => Game.AlternativeName(x.Alternative) == way }));
    }

    /// <summary>Casts a card with just this mana, whatever part of it is for {X}, in the way named; <paramref name="exact"/> also sees that less isn't enough.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool exact = true)
    {
        var who = by ?? P0;
        if (exact)
            foreach (var less in TooLittle(mana)) Assert.True(Way(game, card, less, way, who) is null, $"castable for {less}");
        var cast = Way(game, card, mana, way, who);
        Assert.True(cast is not null, "not castable");
        game.Take(cast, who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId Spend(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool exact = true) =>
        Spend(game, Add(game, card, by, Zone.Hand), mana, way, by, settle, exact);

    // ---- Searches of one's own library ----

    [Theory]
    [InlineData("Reach the Horizon", "{3}{G}", "Forest", "Island;Starting Town;Taiga;Elk 1/1 {G}", "Forest,Island,Starting Town ≤2", "Tapped Forest")]
    [InlineData("Reach the Horizon", "{3}{G}", "Starting Town|Island", "Island;Starting Town;Taiga;Elk 1/1 {G}", "Forest,Island,Starting Town ≤2", "Tapped Island,Tapped Starting Town")]
    [InlineData("Circuitous Route", "{3}{G}", "Forest", "Island;Boros Guildgate;Taiga;Elk 1/1 {G}", "Boros Guildgate,Forest,Island ≤2", "Tapped Forest,Tapped Forest")]
    [InlineData("Circuitous Route", "{3}{G}", "Boros Guildgate|Island", "Island;Boros Guildgate;Taiga;Elk 1/1 {G}", "Boros Guildgate,Forest,Island ≤2", "Tapped Boros Guildgate,Tapped Island")]
    [InlineData("Farseek", "{1}{G}", "Taiga", "Island;Plains;Swamp;Mountain;Taiga;Boros Guildgate;Elk 1/1 {G}", "Island,Mountain,Plains,Swamp,Taiga ≤1", "Tapped Taiga")]
    [InlineData("Spoils of Victory", "{2}{G}", "Taiga", "Island;Plains;Swamp;Mountain;Taiga;Boros Guildgate;Elk 1/1 {G}", "Forest,Island,Mountain,Plains,Swamp,Taiga ≤1", "Untapped Taiga")]
    [InlineData("Deathbellow War Cry", "{5}{R}{R}{R}", "B|C|D|E", "A 2/2 Minotaur {R};A 2/2 Minotaur {R};B 2/2 Minotaur {R};C 2/2 Minotaur {R};D 2/2 Minotaur {R};E 2/2 Minotaur {R};Elk 1/1 {G};Helm:Artifact/Minotaur {2}", "A,B,C,D,E ≤4", "Untapped B,Untapped C,Untapped D,Untapped E")]
    [InlineData("Deathbellow War Cry", "{5}{R}{R}{R}", "A|B", "A 2/2 Minotaur {R};A 2/2 Minotaur {R};B 2/2 Minotaur {R}", "A,B ≤2", "Untapped A,Untapped B")]
    [InlineData("Unmarked Grave", "{1}{B}", "Elk", "Elk 1/1 {G};Hero:Legendary,Creature {W};Relic:Artifact {1}", "Elk,Forest,Relic ≤1", "Graveyard Elk")]
    [InlineData("Buried Alive", "{2}{B}", "Elk|Ox", "Elk 1/1 {G};Elk 1/1 {G};Ox 2/2 {G};Rat 1/1 {B};Relic:Artifact {1}", "Elk,Ox,Rat ≤3", "Graveyard Elk,Graveyard Elk,Graveyard Ox")]
    [InlineData("Entomb", "{B}", "Relic", "Elk 1/1 {G};Hero:Legendary,Creature {W};Relic:Artifact {1}", "Elk,Forest,Hero,Relic ≤1", "Graveyard Relic")]
    [InlineData("Shared Summons", "{3}{G}{G}", "Elk", "Elk 1/1 {G};Elk 1/1 {G};Ox 2/2 {G};Relic:Artifact {1}", "Elk,Ox ≤2", "Shown Elk")]
    [InlineData("Shared Summons", "{3}{G}{G}", "Ox|Rat", "Elk 1/1 {G};Elk 1/1 {G};Ox 2/2 {G};Rat 1/1 {B};Relic:Artifact {1}", "Elk,Ox,Rat ≤2", "Shown Ox,Shown Rat")]
    [InlineData("Selective Memory", "{3}{U}", "Elk|Relic", "Elk 1/1 {G};Elk 1/1 {G};Relic:Artifact {1};Ox 2/2 {G};Taiga", "Elk,Ox,Relic ≤4", "Exile Elk,Exile Elk,Exile Relic")]
    [InlineData("Mana Severance", "{1}{U}", "Island|Taiga", "Island;Island;Taiga;Ox 2/2 {G}", "Forest,Island,Taiga ≤43", "Exile Island,Exile Island,Exile Taiga")]
    public void A_spell_takes_what_it_names_from_your_library(string name, string cost, string wants, string stock, string offers, string fetched)
    {
        var game = Open(new Do(wants));
        Stock(game, stock);
        Stock(game, stock, P1);
        var it = Spend(game, name, cost);
        Assert.Equal(("0: " + offers, fetched, "1:0", Zone.Graveyard), (Offers(game), Fetched(game), Shuffles(game), In(game, it)));
    }

    [Theory]
    [InlineData("Diabolic Revelation", "{2}{3}{B}{B}", "Elk|Relic", "Elk 1/1 {G};Relic:Artifact {1};Ox 2/2 {G}", "Elk,Forest,Ox,Relic ≤2", "Hand Elk,Hand Relic")]
    [InlineData("Diabolic Revelation", "{1}{3}{B}{B}", "Elk|Relic", "Elk 1/1 {G};Relic:Artifact {1};Ox 2/2 {G}", "Elk,Forest,Ox,Relic ≤1", "Hand Elk")]
    [InlineData("Begin the Invasion", "{2}{W}{U}{B}{R}{G}", "Invasion of Azgol // Ashen Reaper|Invasion of Xerex // Vertex Paladin", "Invasion of Azgol // Ashen Reaper;Invasion of Xerex // Vertex Paladin;Invasion of Eldraine // Prickle Faeries;Elk 1/1 {G}",
        "Invasion of Azgol // Ashen Reaper,Invasion of Eldraine // Prickle Faeries,Invasion of Xerex // Vertex Paladin ≤2", "Untapped Invasion of Azgol // Ashen Reaper,Untapped Invasion of Xerex // Vertex Paladin")]
    [InlineData("Begin the Invasion", "{2}{W}{U}{B}{R}{G}", "Invasion of Azgol // Ashen Reaper", "Invasion of Azgol // Ashen Reaper;Invasion of Azgol // Ashen Reaper;Invasion of Eldraine // Prickle Faeries;Elk 1/1 {G}",
        "Invasion of Azgol // Ashen Reaper,Invasion of Eldraine // Prickle Faeries ≤2", "Untapped Invasion of Azgol // Ashen Reaper")]
    public void A_spell_takes_as_many_cards_as_its_X(string name, string mana, string wants, string stock, string offers, string fetched)
    {
        var game = Open(new Do(wants));
        Stock(game, stock);
        Spend(game, name, mana, exact: false);
        Assert.Equal(("0: " + offers, fetched, "1:0"), (Offers(game), Fetched(game), Shuffles(game)));
    }

    [Theory]
    [InlineData(2, 14, "Elk,Elk,Elk,Elk", "Ox")]
    [InlineData(1, 17, "Elk,Elk,Elk", "Ox")]
    [InlineData(0, 20, "Elk,Elk", "Ox")]
    public void Thought_Hemorrhage_burns_for_each_named_card_in_hand_and_exiles_them_all(int held, int life, string gone, string hand)
    {
        var game = Open(new Do("P1|Elk"), names: "Elk");
        var there = Add(game, "Elk 1/1 {G}", P1);
        var mine = Add(game, "Elk 1/1 {G}", zone: Zone.Graveyard);
        for (var i = 0; i < held; i++) Add(game, "Elk 1/1 {G}", P1, Zone.Hand);
        Adds(game, "Ox 2/2 {G}", P1, Zone.Hand);
        Adds(game, "Elk 1/1 {G};Ox 2/2 {G}", P1, Zone.Graveyard);
        Stock(game, "Elk 1/1 {G};Ox 2/2 {G}", P1);
        Spend(game, "Thought Hemorrhage", "{2}{B}{R}");
        Assert.Equal(($"20:{life}", gone, hand, "Ox", "0:1"), (Lives(game), Exiled(game, P1), InHand(game, P1), Grave(game, P1), Shuffles(game)));
        Assert.Equal("Battlefield,Graveyard", Zones(game, there, mine));
        Assert.DoesNotContain(game.State.Player(P1).Library, x => game.State.Object(x).Card.Name == "Elk");
    }

    [Theory]
    [InlineData("Foe", true, "Untapped Island'", "0:1")]
    [InlineData("Foe", false, "", "0:0")]
    [InlineData("Stone", true, "Untapped Island'", "0:1")]
    public void Assassins_Trophy_destroys_any_permanent_of_theirs_and_gives_them_a_basic_land(string target, bool searches, string fetched, string shuffles)
    {
        var game = Open(new Do(target), new Do("Island", yes: searches));
        Add(game, "Mine 2/2 {G}");
        Adds(game, "Foe 2/2 {G};Stone 2/2 {G} Indestructible;Swamp", P1);
        Stock(game, "Island;Taiga;Elk 1/1 {G}", P1);
        Spend(game, "Assassin's Trophy", "{B}{G}");
        Assert.Equal((fetched, shuffles), (Fetched(game), Shuffles(game)));
        Assert.Equal(target == "Foe" ? "Foe" : "", Grave(game, P1));
        Assert.StartsWith("0 Choose", Prompts(game));
        Assert.Contains("[Foe,Stone,Swamp ≤1]", Prompts(game));
        if (searches) Assert.Equal("1: Island,Plains ≤1", Offers(game, "Search: "));
    }

    [Theory]
    [InlineData("Foe", true)]
    [InlineData("Ship", true)]
    [InlineData("Foe", false)]
    public void Light_Years_from_Home_exiles_a_creature_or_Spacecraft_and_its_controller_may_find_a_land(string target, bool searches)
    {
        var game = Open(new Do(target), new Do("Island", yes: searches));
        Adds(game, "Ship:Artifact/Spacecraft {3};Relic:Artifact {2}", P1);
        var lent = Add(game, "Foe 2/2 {G}");
        Give(game, lent, P1);
        Stock(game, "Island;Taiga", P1);
        Stock(game, "Island");
        Spend(game, "70,000 Light-Years from Home", "{1}{W}");
        Assert.Equal((target == "Foe" ? "Foe" : "", target == "Ship" ? "Ship" : ""), (Exiled(game), Exiled(game, P1)));
        Assert.Contains("[Foe,Ship ≤1]", Prompts(game));
        Assert.Equal(searches ? ("Shown Island'", "0:1", "1: Island,Plains ≤1") : ("", "0:0", ""), (Fetched(game), Shuffles(game), Offers(game, "Search: ")));
    }

    [Theory]
    [InlineData("{2}{G}{G}", true, "Shown Elk,Shown Ox,Shown Rat',Shown Rat'", "1:1")]
    [InlineData("{1}{G}{G}", true, "Shown Elk,Shown Rat'", "1:1")]
    [InlineData("{2}{G}{G}", false, "Shown Elk,Shown Ox", "1:0")]
    public void Weird_Harvest_lets_each_player_find_X_creatures(string mana, bool theyToo, string fetched, string shuffles)
    {
        var game = Open(new Do("Elk|Ox"), new Do("Rat", yes: theyToo));
        Stock(game, "Elk 1/1 {G};Ox 2/2 {G};Rat 1/1 {B};Relic:Artifact {1}");
        Stock(game, "Rat 1/1 {B};Rat 1/1 {B};Rat 1/1 {B};Relic:Artifact {1}", P1);
        Spend(game, "Weird Harvest", mana, exact: false);
        Assert.Equal((fetched, shuffles), (Fetched(game), Shuffles(game)));
        Assert.StartsWith($"0: Elk,Ox,Rat ≤{mana[1]}", Offers(game, "Search: "));
    }

    [Theory]
    [InlineData("{3}{G}", 0)]
    [InlineData("{1}{G}", 1)]
    [InlineData("{G}", 2)]
    public void March_of_Burgeoning_Life_finds_the_twin_of_a_creature_cheaper_than_X(string mana, int pitched)
    {
        var game = Open(new Do("Elk|Leaf"));
        Adds(game, "Elk 2/2 {1}{G};Ox 3/3 {2}{G}", P1);
        Stock(game, "Elk 2/2 {1}{G};Ox 3/3 {2}{G};Rat 1/1 {B}");
        for (var i = 0; i < pitched; i++) Add(game, "Leaf:Sorcery {5}{G}", zone: Zone.Hand);
        var red = Add(game, "Coal:Sorcery {R}", zone: Zone.Hand);
        Spend(game, "March of Burgeoning Life", mana, exact: false);
        Assert.Equal(("Tapped Elk", "1:0", pitched, Zone.Hand), (Fetched(game), Shuffles(game), Exiled(game).Split("Leaf").Length - 1, In(game, red)));
        Assert.Equal("0: Elk ≤1", Offers(game, "Search: "));
    }

    [Fact]
    public void March_of_Burgeoning_Life_cannot_aim_at_a_creature_of_mana_value_X()
    {
        var game = Open(new Do("Elk"));
        Add(game, "Elk 2/2 {1}{G}", P1);
        var it = Add(game, "March of Burgeoning Life", zone: Zone.Hand);
        Assert.Null(Way(game, it, "{2}{G}"));
        Assert.NotNull(Way(game, it, "{3}{G}"));
    }

    [Theory]
    [InlineData("Swamp|Taiga|Island", 2, "Scapeshift,Swamp,Swamp", "Tapped Island,Tapped Taiga")]
    [InlineData("Swamp|Mountain|Taiga", 3, "Mountain,Scapeshift,Swamp,Swamp", "Tapped Taiga")]
    public void Scapeshift_trades_lands_for_as_many_others(string wants, int count, string given, string fetched)
    {
        var game = Open(new Do(wants));
        Adds(game, "Swamp;Swamp;Mountain;Plains");
        Stock(game, "Island;Taiga;Elk 1/1 {G}");
        Spend(game, "Scapeshift", "{2}{G}{G}", settle: false);
        Assert.Equal("Mountain,Plains,Swamp,Swamp", Board(game));
        Settle(game);
        Assert.Equal((given, fetched, "1:0"), (Grave(game), Fetched(game), Shuffles(game)));
        Assert.Equal($"0: Forest,Island,Taiga ≤{count}", Offers(game, "Search: "));
    }

    [Theory]
    [InlineData("Bifurcate", "{3}{G}", "Elk ≤1")]
    [InlineData("Mask of the Mimic", "{U}", "Elk ≤1")]
    public void A_spell_puts_the_twin_of_a_nontoken_creature_onto_the_battlefield(string name, string cost, string offers)
    {
        var game = Open(new Do("Elk|Mine"));
        var mine = Add(game, "Mine 1/1 {G}");
        Add(game, "Elk 2/2 {1}{G}", P1);
        Put(game, Any("Ape 2/2 {G}") with { IsToken = true }, P1);
        Stock(game, "Elk 2/2 {1}{G};Ape 2/2 {G};Mine 1/1 {G}");
        Spend(game, name, cost);
        Assert.Equal(("0: " + offers, "Untapped Elk", "1:0"), (Offers(game, "Search: "), Fetched(game), Shuffles(game)));
        Assert.Equal(name == "Bifurcate" ? Zone.Battlefield : Zone.Graveyard, In(game, mine));
        Assert.DoesNotContain("Ape", Prompts(game));
    }

    [Fact]
    public void Mask_of_the_Mimic_asks_for_a_creature_to_sacrifice()
    {
        var game = Open(new Do("Elk"));
        Add(game, "Elk 2/2 {1}{G}", P1);
        Assert.Null(Way(game, Add(game, "Mask of the Mimic", zone: Zone.Hand), "{U}"));
    }

    [Fact]
    public void Harrow_trades_a_land_for_two_untapped_basics()
    {
        var game = Open(new Do("Plains|Island|Swamp"));
        Stock(game, "Island;Swamp;Taiga");
        var it = Add(game, "Harrow", zone: Zone.Hand);
        Assert.Null(Way(game, it, "{2}{G}"));
        Adds(game, "Plains;Mountain");
        Spend(game, it, "{2}{G}", settle: false);
        Assert.Equal("Mountain", Board(game));
        Settle(game);
        Assert.Equal(("0: Forest,Island,Swamp ≤2", "Untapped Island,Untapped Swamp", "1:0", "Harrow,Plains"), (Offers(game, "Search: "), Fetched(game), Shuffles(game), Grave(game)));
    }

    [Theory]
    [InlineData("Mine 1/1 {1}{G}", "C,D ≤1", "C 2/2 with 1")]
    [InlineData("Mine 1/1 {G}", "B ≤1", "B 2/2 with 1")]
    public void Neoform_turns_a_creature_into_one_that_costs_one_more(string given, string offers, string found)
    {
        var game = Open(new Do("Mine|C|B"));
        Stock(game, "A 1/1 {G};B 1/1 {1}{G};C 1/1 {2}{G};D 1/1 {1}{G}{G};E 1/1 {3}{G};Relic:Artifact {2};Rock:Artifact {3}");
        var it = Add(game, "Neoform", zone: Zone.Hand);
        Assert.Null(Way(game, it, "{G}{U}"));
        var mine = Add(game, given);
        Spend(game, it, "{G}{U}");
        var came = game.State.Battlefield.Single();
        Assert.Equal(("0: " + offers, found, "1:0", Zone.Graveyard), (Offers(game, "Search: "), $"{came.Card.Name} {PT(game, came.Id)} with {Counters(game, came.Id)}", Shuffles(game), In(game, mine)));
    }

    [Fact]
    public void Carnivorous_Cultivator_casts_Enroot_and_takes_lands_back()
    {
        var game = Open(new Do("Island|Taiga"));
        Stock(game, "Island;Taiga;Elk 1/1 {G}");
        var it = Spend(game, "Carnivorous Cultivator // Enroot", "{1}{G}");
        Assert.Equal(("2/3", true, true), (PT(game, it), Has(game, it, "Deathtouch"), Game.IsPrepared(game.State.Object(it))));
        Spend(game, it, "{G}", "a copy of its spell");
        Assert.Equal(("0: Forest,Island,Taiga ≤1", "Graveyard Island", "1:0", false, Zone.Battlefield), (Offers(game, "Search: "), Fetched(game), Shuffles(game), Game.IsPrepared(game.State.Object(it)), In(game, it)));
        Assert.Null(Way(game, it, "{G}", "a copy of its spell"));
        game.Emit(new SummoningSicknessCleared(P0));
        Add(game, "Ape 2/2 {G}", zone: Zone.Graveyard);
        var wall = Add(game, "Wall 0/5 {G}", P1);
        Fight(game, [it], (wall, it));
        Assert.Equal(("Ape,Island", Zone.Graveyard), (Grave(game), In(game, wall)));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(("20:18", "Ape", "Island"), (Lives(game), Grave(game), InHand(game)));
    }

    [Theory]
    [InlineData("{G}")]
    [InlineData("{W}")]
    public void Flower_finds_a_basic_Forest_or_Plains(string mana)
    {
        var game = Open(new Do("Plains"));
        Stock(game, "Island;Plains;Taiga;Elk 1/1 {G}");
        Spend(game, "Flower // Flourish", mana);
        Assert.Equal(("0: Forest,Plains ≤1", "Shown Plains", "1:0"), (Offers(game), Fetched(game), Shuffles(game)));
    }

    [Fact]
    public void Flourish_makes_your_creatures_larger_for_a_turn()
    {
        var game = Open();
        var (mine, foe) = (Add(game, "Elk 1/1 {G}"), Add(game, "Elk 1/1 {G}", P1));
        Spend(game, "Flower // Flourish", "{4}{G}{W}", "back");
        Assert.Equal(("3/3", "1/1"), (PT(game, mine), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, mine));
    }

    [Theory]
    [InlineData(Zone.Library, "")]
    [InlineData(Zone.Graveyard, "Island")]
    public void Journey_for_the_Elixir_finds_a_basic_land_and_Jiang_Yanggu_in_library_or_graveyard(Zone where, string buried)
    {
        var game = Open(new Do("Island|Jiang Yanggu"));
        Add(game, "Jiang_Yanggu:Legendary,Planeswalker {3}{G}", zone: where);
        Adds(game, buried, zone: Zone.Graveyard);
        Stock(game, buried == "" ? "Island;Taiga" : "Taiga");
        Adds(game, "Elk 1/1 {G};Jiang Yanggu, Wildcrafter", zone: Zone.Graveyard);
        Spend(game, "Journey for the Elixir", "{2}{G}");
        Assert.Equal(("Island,Jiang Yanggu", "1:0", "Elk,Jiang Yanggu, Wildcrafter,Journey for the Elixir"), (InHand(game), Shuffles(game), Grave(game)));
        Assert.Equal(2, Shown(game).Count(x => In(game, x) == Zone.Hand));
    }

    [Theory]
    [InlineData("{B}{B}{B}", 2, "A,B,Forest ≤1")]
    [InlineData("{6}", 3, "A,B,C,Forest ≤1")]
    [InlineData("{4}{B}", 0, "Forest ≤1")]
    public void Beseech_the_Queen_finds_a_card_no_dearer_than_your_lands_are_many(string mana, int lands, string offers)
    {
        var game = Open(new Do("B|Forest"));
        Stock(game, "A 1/1 {G};B 1/1 {1}{G};C 1/1 {2}{G};D 1/1 {3}{G}");
        for (var i = 0; i < lands; i++) Add(game, "Island");
        Adds(game, "Island;Island;Island;Island", P1);
        var it = Spend(game, "Beseech the Queen", mana, exact: false);
        Assert.Equal(("0: " + offers, lands > 0 ? "Shown B" : "Shown Forest", "1:0", 6), (Offers(game), Fetched(game), Shuffles(game), game.State.Object(it).Card.ManaCost.ManaValue));
    }

    [Fact]
    public void Beseech_the_Queen_costs_two_mana_or_a_black_one_thrice()
    {
        var game = Open();
        var it = Add(game, "Beseech the Queen", zone: Zone.Hand);
        Assert.Equal((false, false, false, true), (Way(game, it, "{5}") is not null, Way(game, it, "{3}{B}") is not null, Way(game, it, "{1}{B}{B}") is not null, Way(game, it, "{2}{B}{B}") is not null));
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Library)]
    public void Verdant_Crescendo_fetches_a_basic_land_and_Nissa(Zone where)
    {
        var game = Open(new Do("Island|Nissa, Nature's Artisan"));
        Add(game, "Nissa, Nature's Artisan", zone: where);
        Stock(game, "Island;Taiga;Nissa, Genesis Mage");
        Spend(game, "Verdant Crescendo", "{3}{G}");
        Assert.Equal(("Island", "Nissa, Nature's Artisan"), (Board(game), InHand(game)));
        Assert.True(Tapped(game, game.State.Battlefield.Single().Id));
        Assert.Contains(Shown(game), x => In(game, x) == Zone.Hand);
        Assert.StartsWith("0: Forest,Island ≤1", Offers(game));
        Assert.Equal("1:0", Shuffles(game));
    }

    [Fact]
    public void Sanar_casts_a_Wild_Idea_and_then_makes_Treasures()
    {
        var game = Open(new Do("Blaze"));
        Stock(game, "Blaze;Opt;Elk 1/1 {G}");
        var it = Spend(game, "Sanar, Unfinished Genius // Wild Idea", "{U}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("0/4", true, false), (PT(game, it), Game.IsPrepared(game.State.Object(it)), Offered(game, it, "", "Treasure")));
        Spend(game, it, "{3}{U}{R}", "a copy of its spell");
        Assert.Equal(("0: Blaze,Opt ≤1", "Shown Blaze", "1:0", false), (Offers(game), Fetched(game), Shuffles(game), Game.IsPrepared(game.State.Object(it))));
        Pay(game, it, "{T}", "Treasure");
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Offered(game, it, "", "Treasure"));
    }

    [Theory]
    [InlineData("Mine 1/1 {G}", "Elk,Gold ≤1")]
    [InlineData("Mine 1/1 {U}{R}", "Gold,Rat ≤1")]
    [InlineData("Mine 1/1 {2}", "")]
    [InlineData("", "")]
    public void Ringsight_finds_a_card_of_a_color_of_your_Ring_bearer(string bearer, string offers)
    {
        var game = Open(new Do("Mine|Gold"));
        Adds(game, bearer);
        Add(game, "Hero:Legendary,Creature {W}", P1);
        Stock(game, "Elk 1/1 {G};Gold 1/1 {G}{U};Rat 1/1 {R};Dog 1/1 {W};Relic:Artifact {1}");
        Spend(game, "Ringsight", "{1}{U}{B}");
        Assert.Equal((offers == "" ? "" : "0: " + offers, offers == "" ? "" : "Shown Gold", "1:0"), (Offers(game), Fetched(game), Shuffles(game)));
        if (bearer != "") Assert.Contains("Legendary", Now(game, game.State.Battlefield.Single(x => x.Controller == P0).Id).Supertypes);
    }

    [Fact]
    public void Pack_Hunt_finds_three_twins_of_a_creature()
    {
        var game = Open(new Do("Elk"));
        Adds(game, "Elk 2/2 {1}{G}", P1);
        Stock(game, "Elk 2/2 {1}{G};Elk 2/2 {1}{G};Elk 2/2 {1}{G};Elk 2/2 {1}{G};Ox 2/2 {G}");
        Spend(game, "Pack Hunt", "{3}{G}");
        Assert.Equal(("0: Elk ≤3", "Shown Elk,Shown Elk,Shown Elk", "1:0"), (Offers(game), Fetched(game), Shuffles(game)));
    }

    [Fact]
    public void Secret_Salvage_exiles_a_card_and_finds_all_of_its_name()
    {
        var game = Open(new Do("Elk"));
        Adds(game, "Elk 2/2 {1}{G};Forest", zone: Zone.Graveyard);
        Adds(game, "Ox 2/2 {1}{G}", P1, Zone.Graveyard);
        Stock(game, "Elk 2/2 {1}{G};Elk 2/2 {1}{G};Elk 2/2 {1}{G};Elk 2/2 {1}{G};Ox 2/2 {G}");
        Spend(game, "Secret Salvage", "{3}{B}{B}");
        Assert.Equal(("0: Elk ≤4", "Shown Elk,Shown Elk,Shown Elk,Shown Elk", "1:0", "Elk"), (Offers(game), Fetched(game), Shuffles(game), Exiled(game)));
        Assert.Contains("[Elk ≤1]", Prompts(game));
    }

    [Fact]
    public void Rites_of_Spring_trades_cards_of_the_hand_for_basic_lands()
    {
        var game = Open(new Do("Ox|Island"));
        Adds(game, "Ox 2/2 {G};Ox 2/2 {G};Rat 1/1 {B}", zone: Zone.Hand);
        Stock(game, "Island;Island;Island;Taiga");
        Spend(game, "Rites of Spring", "{1}{G}", settle: false);
        Assert.Equal("Ox,Ox,Rat", InHand(game));
        Settle(game);
        Assert.Equal(("0: Forest,Island ≤2", "Shown Island,Shown Island", "1:0", "Ox,Ox,Rites of Spring"), (Offers(game), Fetched(game), Shuffles(game), Grave(game)));
    }

    [Theory]
    [InlineData("hand", "Shown Elk")]
    [InlineData("graveyard", "Graveyard Elk")]
    public void Dinas_Guidance_puts_a_creature_where_you_like(string where, string fetched)
    {
        var game = Open(new Do("Elk", says: where));
        Stock(game, "Elk 2/2 {1}{G};Ox 2/2 {G};Relic:Artifact {1}");
        Spend(game, "Dina's Guidance", "{1}{B}{G}");
        Assert.Equal(("0: Elk,Ox ≤1", fetched, "1:0"), (Offers(game, "Search: "), Fetched(game), Shuffles(game)));
        Assert.Contains(Shown(game), x => game.State.Object(x).Card.Name == "Elk");
    }

    [Theory]
    [InlineData("hand", "Hand Relic")]
    [InlineData("graveyard", "Graveyard Relic")]
    public void Dark_Tutor_is_cast_from_the_graveyard_alone_and_exiled(string where, string fetched)
    {
        var game = Open(new Do("Relic", says: where));
        Stock(game, "Elk 2/2 {1}{G};Relic:Artifact {1}");
        Assert.Null(Way(game, Add(game, "Hela, Mistress of Darkness // Dark Tutor", zone: Zone.Hand), "{1}{B}{B}", "back"));
        var it = Add(game, "Hela, Mistress of Darkness // Dark Tutor", zone: Zone.Graveyard);
        Spend(game, it, "{1}{B}{B}", "back");
        Assert.Equal(("0: Elk,Forest,Relic ≤1", fetched, "1:0", "17:20", Zone.Exile), (Offers(game, "Search: "), Fetched(game), Shuffles(game), Lives(game), In(game, it)));
    }

    [Fact]
    public void Hela_makes_Zombies_once_in_each_of_your_turns()
    {
        var game = Open();
        var it = Spend(game, "Hela, Mistress of Darkness // Dark Tutor", "{4}{B}{B}");
        Assert.Equal("6/6", PT(game, it));
        Wants(game, new Do(yes: false));
        Hit(game, it, P1, 5, false);
        Assert.Equal("", Made(game));
        Wants(game, new Do());
        Hit(game, it, P1, 2, false);
        Assert.Equal("2/2 Black Creature Zombie tapped; 2/2 Black Creature Zombie tapped", Made(game));
        Hit(game, it, P0, 1, false);
        Assert.Equal(2, Tokens(game).Count);
        Next(game, P1);
        Hit(game, it, P1, 1, false);
        Assert.Equal(2, Tokens(game).Count);
        Next(game, P0);
        Hit(game, it, P0, 1, false);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true, "Relic", "")]
    [InlineData(false, "Forest,Forest,Forest", "Relic")]
    public void Distant_Memories_gives_the_card_or_three_others(bool agrees, string hand, string exiled)
    {
        var game = Open(new Do("Relic"), new Do(yes: agrees));
        Stock(game, "Relic:Artifact {1}");
        Spend(game, "Distant Memories", "{2}{U}{U}");
        Assert.Equal((hand, exiled, "1:0"), (InHand(game), Exiled(game), Shuffles(game)));
        Assert.Contains(NotesOf(game).Asked, x => x.Player == 1);
    }

    [Theory]
    [InlineData("Loyal Tutor", "{W}", "Walker", "Walker ≤1", "Walker", true, 20)]
    [InlineData("Congregation at Dawn", "{G}{G}{W}", "Elk|Ox", "Elk,Ox,Rat ≤3", "Elk,Elk,Ox", true, 20)]
    [InlineData("Cruel Tutor", "{2}{B}", "Relic", "Elk,Forest,Ox,Rat,Relic,Walker ≤1", "Relic", false, 18)]
    public void A_tutor_puts_its_cards_on_top_after_the_shuffle(string name, string cost, string wants, string offers, string top, bool shown, int life)
    {
        var game = Open(new Do(wants));
        Stock(game, "Elk 2/2 {1}{G};Elk 2/2 {1}{G};Ox 2/2 {G};Rat 1/1 {B};Relic:Artifact {1};Walker:Planeswalker {3}");
        Spend(game, name, cost);
        var ids = game.State.Player(P0).Library.Take(top.Split(',').Length).ToList();
        Assert.Equal(("0: " + offers, top, "1:0", $"{life}:20"), (Offers(game, "Search: "), Sorted(game, ids), Shuffles(game), Lives(game)));
        Assert.Equal(shown, ids.All(Shown(game).Contains));
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(2, "Ape,Ape", "Elk,Ox")]
    [InlineData(1, "Ape", "Elk")]
    public void Insidious_Dreams_trades_X_cards_of_the_hand_for_the_next_draws(int x, string given, string top)
    {
        var game = Open(new Do("Ape|Elk|Ox", number: x));
        Adds(game, "Ape 1/1 {G};Ape 1/1 {G};Bee 1/1 {G}", zone: Zone.Hand);
        if (x == 1) game.MoveToZone(game.State.Player(P0).Hand[0], Zone.Exile);
        Stock(game, "Elk 2/2 {1}{G};Ox 2/2 {G};Rat 1/1 {B}");
        Spend(game, "Insidious Dreams", "{3}{B}", settle: false);
        Assert.Equal(given, Grave(game));
        Settle(game);
        Assert.Equal(($"0: Elk,Forest,Ox,Rat ≤{x}", top, "1:0", "Bee"), (Offers(game, "Search: "), string.Join(",", OnTop(game, x).Split(',').Order()), Shuffles(game), InHand(game)));
    }

    [Fact]
    public void Nissas_Encouragement_finds_each_of_three_cards_in_library_or_graveyard()
    {
        var game = Open(new Do("Forest|Brambleweft Behemoth|Nissa, Genesis Mage"));
        Stock(game, "Brambleweft Behemoth;Brambleweft Behemoth;Taiga");
        Adds(game, "Nissa, Genesis Mage;Elk 1/1 {G}", zone: Zone.Graveyard);
        Spend(game, "Nissa's Encouragement", "{4}{G}");
        Assert.Equal(("Brambleweft Behemoth,Forest,Nissa, Genesis Mage", "1:0", "Elk,Nissa's Encouragement"), (InHand(game), Shuffles(game), Grave(game)));
        Assert.Equal(3, Shown(game).Count(x => In(game, x) == Zone.Hand));
    }

    [Fact]
    public void Final_Parting_finds_a_card_for_the_hand_and_one_for_the_graveyard()
    {
        var game = Open(new Do("Elk|Ox"));
        Stock(game, "Elk 2/2 {1}{G};Ox 2/2 {G};Rat 1/1 {B}");
        Spend(game, "Final Parting", "{3}{B}{B}");
        Assert.Equal(("0: Elk,Forest,Ox,Rat ≤2", "1:0", 1), (Offers(game, "Search: "), Shuffles(game), Hand(game)));
        Assert.Contains(Fetched(game), new[] { "Graveyard Elk,Hand Ox", "Graveyard Ox,Hand Elk" });
    }

    // ---- Spells on creatures, colors and the stack ----

    [Theory]
    [InlineData(0, 0, "{R}{R}")]
    [InlineData(1, 1, "{R}{R}{R}{R}")]
    [InlineData(2, 0, "{R}{R}{R}{R}")]
    public void Rite_of_Flame_counts_its_like_in_every_graveyard(int mine, int theirs, string made)
    {
        var game = Open();
        for (var i = 0; i < mine; i++) Add(game, "Rite of Flame", zone: Zone.Graveyard);
        for (var i = 0; i < theirs; i++) Add(game, "Rite of Flame", P1, Zone.Graveyard);
        Add(game, "Blaze", P1, Zone.Graveyard);
        Spend(game, "Rite of Flame", "{R}");
        var pool = game.State.Player(P0).Pool;
        Assert.Equal(Symbols(made).Count, pool.Total);
        Assert.NotNull(Way(game, Add(game, "Any:Sorcery " + made, zone: Zone.Hand), made));
        Spend(game, "Rite of Flame", "{R}");
        Spend(game, Add(game, "Red:Sorcery {R}{R}{R}", zone: Zone.Hand), "{R}{R}{R}");
    }

    [Fact]
    public void Blades_of_Velis_Vel_sharpen_two_creatures_of_every_type()
    {
        var game = Open(new Do("Mine|Foe"));
        var (mine, foe, other) = (Add(game, "Mine 1/1 Elk {G}"), Add(game, "Foe 2/2 Ox {G}", P1), Add(game, "Other 1/1 Elk {G}"));
        Add(game, "Goblin King");
        Spend(game, "Blades of Velis Vel", "{1}{R}");
        Assert.Equal(("4/2", "5/3", "1/1"), (PT(game, mine), PT(game, foe), PT(game, other)));
        Assert.Contains("≤2]", Prompts(game));
        Next(game, P1);
        Assert.Equal(("1/1", "2/2"), (PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData("P0", "2/3", "2/2")]
    [InlineData("P1", "1/1", "3/4")]
    public void Shields_of_Velis_Vel_guard_all_creatures_of_one_player(string player, string mine, string foe)
    {
        var game = Open(new Do(player));
        var (elk, ox) = (Add(game, "Mine 1/1 Elk {G}"), Add(game, "Foe 2/2 Ox {G}", P1));
        var king = Add(game, "Goblin King");
        Spend(game, "Shields of Velis Vel", "{W}");
        Assert.Equal((mine, foe), (PT(game, elk), PT(game, ox)));
        Assert.Equal(player == "P0" ? "2/3" : "2/2", PT(game, king));
        var late = Add(game, "Late 1/1 Elk {G}");
        Assert.Equal("1/1", PT(game, late));
        Next(game, P1);
        Assert.Equal(("1/1", "2/2"), (PT(game, elk), PT(game, ox)));
    }

    [Theory]
    [InlineData("Blades of Velis Vel")]
    [InlineData("Shields of Velis Vel")]
    public void A_kindred_changeling_is_a_card_of_every_creature_type(string name)
    {
        var game = Open(new Do(name));
        Stock(game, name + ";Opt");
        Spend(game, "Goblin Matron", "{2}{R}");
        Assert.Equal((name + " ≤1", "Shown " + name), (Offers(game, "Search: ")[3..], Fetched(game)));
    }

    [Fact]
    public void Incite_makes_a_creature_red_and_attack()
    {
        var game = Open(new Do("Foe"));
        var (foe, other) = (Add(game, "Foe 2/2 {G}{U}", P1), Add(game, "Other 2/2 {G}", P1));
        Turn(game, P1);
        Spend(game, "Incite", "{R}");
        Assert.Equal("2/2 Red Creature Foe", Looks(game, foe));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
        Turn(game, P0);
        Assert.Equal("2/2 Blue Green Creature Foe", Looks(game, foe));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("Wall 0/4 {G}", 18)]
    [InlineData("Wall 0/4 {B}", 20)]
    [InlineData("Wall:Artifact,Creature {2}", 20)]
    public void Aphotic_Wisps_make_a_creature_black_and_feared(string blocker, int life)
    {
        var game = Open(new Do("Mine"));
        var (mine, wall) = (Add(game, "Mine 2/2 {G}{U}"), Add(game, blocker, P1));
        Spend(game, "Aphotic Wisps", "{B}");
        Assert.Equal(("2/2 Black Creature Mine", 1), (Looks(game, mine), Hand(game)));
        Fight(game, [mine], (wall, mine));
        Assert.Equal($"20:{life}", Lives(game));
        Next(game, P1);
        Assert.Equal(("2/2 Blue Green Creature Mine", false), (Looks(game, mine), Has(game, mine, "Fear")));
    }

    [Fact]
    public void Fork_copies_a_spell_in_red_at_a_new_target()
    {
        var game = Open(new Do("P1|Lightning Helix"), new Do("P0"));
        Add(game, "Elk 2/2 {G}", P1);
        var helix = Spend(game, "Lightning Helix", "{R}{W}", by: P1, settle: false);
        Spend(game, "Fork", "{R}{R}", settle: false);
        ResolveTop(game);
        Assert.Equal(2, game.State.Stack.Count);
        var copy = game.State.Stack.Last().Source.Value;
        Assert.NotEqual(helix, copy);
        Assert.Equal(("Red", "Red White"), (string.Join(" ", Now(game, copy).Colors), string.Join(" ", Now(game, helix).Colors.OrderBy(x => x.ToString()))));
        ResolveTop(game);
        Assert.Equal("23:17", Lives(game));
        ResolveTop(game);
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Fork_cannot_copy_a_creature_spell()
    {
        var game = Open();
        Turn(game, P1);
        Spend(game, "Elk 2/2 {G}", "{G}", by: P1, settle: false);
        Assert.Null(Way(game, Add(game, "Fork", zone: Zone.Hand), "{R}{R}"));
    }

    [Fact]
    public void They_Went_This_Way_finds_a_land_and_a_Clue()
    {
        var game = Open(new Do("Island"));
        Stock(game, "Island;Taiga");
        Spend(game, "They Went This Way", "{2}{G}");
        Assert.Equal(("0: Forest,Island ≤1", "Tapped Island", "1:0", "Colorless Artifact Clue"), (Offers(game), Fetched(game), Shuffles(game), Made(game)));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, ""), (Hand(game), Made(game)));
    }

    [Theory]
    [InlineData(true, "Colorless Artifact Food")]
    [InlineData(false, "")]
    public void Crumb_and_Get_It_strengthens_and_with_a_gift_makes_indestructible(bool promised, string given)
    {
        var game = Open(new Do("Mine", yes: promised));
        var mine = Add(game, "Mine 1/1 {G}");
        Add(game, "Foe 1/1 {G}", P1);
        Spend(game, "Crumb and Get It", "{W}");
        Assert.Equal(("3/3", promised, given, ""), (PT(game, mine), Has(game, mine, "Indestructible"), Made(game, P1), Made(game)));
        Assert.DoesNotContain("Foe", Prompts(game));
        if (promised)
        {
            Pay(game, Tokens(game, P1)[0].Id, "{2}{T}", by: P1);
            Assert.Equal(("20:23", ""), (Lives(game), Made(game, P1)));
        }
        Next(game, P1);
        Assert.Equal(("1/1", false), (PT(game, mine), Has(game, mine, "Indestructible")));
    }

    [Theory]
    [InlineData(true, "Colorless Artifact Treasure")]
    [InlineData(false, "")]
    public void Bilbos_Gambit_returns_a_spell_and_with_a_gift_stops_all_spells(bool promised, string given)
    {
        var game = Open(new Do("Charm", yes: promised));
        var charm = Spend(game, "Charm:Instant {1}{R}", "{1}{R}", by: P1, settle: false);
        Spend(game, "Bilbo's Gambit", "{1}{W}");
        Assert.Equal((Zone.Hand, given, 0), (In(game, charm), Made(game, P1), game.State.Stack.Count));
        var mine = Add(game, "Spark:Instant {1}", zone: Zone.Hand);
        Assert.Equal((!promised, !promised), (CanCast(game, charm, P1), CanCast(game, mine)));
        Next(game, P1);
        Assert.Equal((true, true), (CanCast(game, charm, P1), CanCast(game, mine)));
    }

    [Theory]
    [InlineData("Give No Ground", "{3}{W}", "3/7", 3)]
    [InlineData("Act of Heroism", "{1}{W}", "3/3", 2)]
    public void An_instant_lets_a_creature_block_several(string name, string cost, string size, int blocks)
    {
        var game = Open(new Do("Mine"), new Do());
        var mine = Add(game, "Mine 1/1 {G}");
        var attackers = Adds(game, "Ape 1/9 {G};Bee 1/9 {G};Cat 1/9 {G}", P1);
        Turn(game, P1);
        if (blocks == 2) game.Tap(mine);
        Spend(game, name, cost);
        Assert.Equal((size, false), (PT(game, mine), Tapped(game, mine)));
        Fight(game, attackers, [.. attackers.Select(x => (mine, x))]);
        Assert.Equal(($"{17 + blocks}:20", blocks), (Lives(game), Damage(game, mine)));
        Turn(game, P0);
        Assert.Equal("1/1", PT(game, mine));
        Turn(game, P1);
        Fight(game, attackers, [.. attackers.Select(x => (mine, x))]);
        Assert.Equal($"{17 + blocks - 2}:20", Lives(game));
    }

    // ---- The top cards of a library ----

    [Theory]
    [InlineData("Island|Swamp", "Shown,Tapped")]
    [InlineData("Island", "Tapped")]
    public void Peregrination_puts_one_basic_land_into_play_and_another_into_the_hand(string wants, string where)
    {
        var game = Open(new Do(wants));
        Stock(game, "Island;Swamp;Taiga");
        Spend(game, "Peregrination", "{3}{G}");
        Assert.Equal(("0: Forest,Island,Swamp ≤2", where, "1:0"), (Offers(game, "Search: "), string.Join(",", Fetched(game).Split(',').Select(x => x.Split(' ')[0]).Order()), Shuffles(game)));
        Assert.Contains("scry", Prompts(game), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Tracker's Instincts", "{1}{G}", null, "Elk 1/1 {G};Ox 2/2 {G};Opt;Relic:Artifact {1};Bee 1/1 {G}", "Elk,Ox ≤1", "Ox", "Elk,Opt,Relic,Tracker's Instincts")]
    [InlineData("Tracker's Instincts", "{1}{G}", null, "Opt;Opt;Opt;Relic:Artifact {1};Bee 1/1 {G}", "", "", "Opt,Opt,Opt,Relic,Tracker's Instincts")]
    [InlineData("Tracker's Instincts", "{2}{U}", "with flashback", "Elk 1/1 {G};Ox 2/2 {G};Opt;Relic:Artifact {1};Bee 1/1 {G}", "Elk,Ox ≤1", "Ox", "Elk,Opt,Relic")]
    [InlineData("Kruphix's Insight", "{2}{G}", null, "A:Enchantment {1};B:Enchantment {1};C:Enchantment {1};D:Enchantment {1};Elk 1/1 {G};Opt;Bee 1/1 {G}", "A,B,C,D ≤3", "B,C,D", "A,Elk,Kruphix's Insight,Opt")]
    [InlineData("Pieces of the Puzzle", "{2}{U}", null, "Opt;Blaze;Fork;Relic:Artifact {1};Elk 1/1 {G};Bee 1/1 {G}", "Blaze,Fork,Opt ≤2", "Blaze,Opt", "Elk,Fork,Pieces of the Puzzle,Relic")]
    public void A_sorcery_reveals_cards_and_keeps_those_of_a_kind(string name, string cost, string way, string library, string offers, string hand, string grave)
    {
        var game = Open(new Do(hand.Replace(',', '|')));
        var top = Stack(game, library);
        var it = Spend(game, Add(game, name, zone: way is null ? Zone.Hand : Zone.Graveyard), cost, way);
        Assert.Equal((offers == "" ? "" : "0: " + offers, hand, grave, "0:0"), (string.Join(" / ", Offers(game, "").Split(" / ").Where(x => x != "")), InHand(game), Grave(game), Shuffles(game)));
        Assert.Equal(top[..^1].ToHashSet(), Shown(game));
        Assert.Equal(Zone.Library, In(game, top[^1]));
        Assert.Equal(way is null ? Zone.Graveyard : Zone.Exile, In(game, it));
    }

    [Fact]
    public void Thranduil_leads_Elves_that_come_with_lands()
    {
        var game = Open();
        var (elf, foe) = (Add(game, "Elf 1/1 {G}"), Add(game, "Elf 1/1 {G}", P1));
        var it = Spend(game, "Thranduil, Sindarin Liege // Silvan Rally", "{2}{G}{U}");
        Assert.Equal(("2/3", "2/2", "1/1"), (PT(game, it), PT(game, elf), PT(game, foe)));
        Put(game, "Forest", P1);
        Settle(game);
        Assert.Empty(Tokens(game));
        PlayLand(game, "Forest");
        Assert.Equal("2/2 Green Creature Elf", Made(game));
        Dies(game, it);
        Assert.Equal("1/1 Green Creature Elf", Made(game));
    }

    [Theory]
    [InlineData("Island|Taiga", "Island,Taiga", "Elk")]
    [InlineData("Island", "Island", "Elk,Taiga")]
    public void Silvan_Rally_mills_four_and_keeps_two_lands(string wants, string hand, string grave)
    {
        var game = Open(new Do(wants));
        Add(game, "Swamp", zone: Zone.Graveyard);
        Stack(game, "Island;Elk 1/1 {G};Taiga;Plains");
        var it = Spend(game, "Thranduil, Sindarin Liege // Silvan Rally", "{1}{G}{U}", "back");
        Assert.Equal((hand, string.Join(",", (grave + ",Plains,Swamp").Split(',').Order()), Zone.Exile), (InHand(game), Grave(game), In(game, it)));
        Assert.Contains("[Island,Plains,Taiga ≤2]", Prompts(game));
        Spend(game, it, "{2}{G}{G}", exact: false);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Hound|Elk|Ox", "Elk,Ox", "Hound,Macabre Waltz,Opt")]
    [InlineData("Elk|Ox", "Hound,Ox", "Elk,Macabre Waltz,Opt")]
    [InlineData("Hound", "", "Elk,Hound,Macabre Waltz,Opt,Ox")]
    public void Macabre_Waltz_returns_up_to_two_creatures_for_a_card(string wants, string hand, string grave)
    {
        var game = Open(new Do(wants, few: true));
        Adds(game, "Elk 1/1 {G};Ox 2/2 {G};Opt", zone: Zone.Graveyard);
        Add(game, "Hound:Artifact {1}", zone: Zone.Hand);
        Spend(game, "Macabre Waltz", "{1}{B}");
        Assert.Equal((hand, grave), (InHand(game), Grave(game)));
        Assert.Contains("[Elk,Ox ≤2]", Prompts(game));
    }

    [Theory]
    [InlineData(6, "1/1")]
    [InlineData(7, "2/2")]
    public void Most_Decrepit_Old_Bird_grows_with_seven_cards_in_your_graveyard(int cards, string size)
    {
        var game = Open();
        for (var i = 0; i < 8; i++) Add(game, "Opt", P1, Zone.Graveyard);
        for (var i = 0; i < cards; i++) Add(game, "Opt", zone: Zone.Graveyard);
        var it = Spend(game, "Most Decrepit Old Bird // Speak Secrets", "{U}");
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Speak_Secrets_mills_four_and_keeps_an_instant_or_sorcery_of_them()
    {
        var game = Open(new Do("Fork|Blaze"));
        Add(game, "Fork", zone: Zone.Graveyard);
        Stack(game, "Opt;Blaze;Elk 1/1 {G};Island;Bee 1/1 {G}");
        var it = Spend(game, "Most Decrepit Old Bird // Speak Secrets", "{1}{U}", "back");
        Assert.Equal(("Blaze", "Elk,Fork,Island,Opt", Zone.Exile, "Bee"), (InHand(game), Grave(game), In(game, it), OnTop(game, 1)));
        Assert.Contains("[Blaze,Opt ≤1]", Prompts(game));
        Spend(game, it, "{U}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Unfinished_Business_returns_a_creature_with_its_gear()
    {
        var game = Open(new Do("Elk|Holy Strength|Bonesplitter"));
        var (elk, strength, splitter) = (Add(game, "Elk 1/1 {G}", zone: Zone.Graveyard), Add(game, "Holy Strength", zone: Zone.Graveyard), Add(game, "Bonesplitter", zone: Zone.Graveyard));
        Adds(game, "Ox 2/2 {G};Relic:Artifact {1}", zone: Zone.Graveyard);
        var other = Add(game, "Mine 1/1 {G}");
        Spend(game, "Unfinished Business", "{3}{W}{W}");
        Assert.Equal(("4/3", "1/1", true, true), (PT(game, elk), PT(game, other), game.State.Object(strength).AttachedTo == elk, game.State.Object(splitter).AttachedTo == elk));
        Assert.Contains("[Bonesplitter,Holy Strength ≤2]", Prompts(game));
        Assert.Equal("Ox,Relic,Unfinished Business", Grave(game));
    }

    [Fact]
    public void Unfinished_Business_leaves_an_Aura_that_cannot_enchant_the_creature()
    {
        var game = Open(new Do("Elk|Wild Growth"));
        var (elk, growth) = (Add(game, "Elk 1/1 {G}", zone: Zone.Graveyard), Add(game, "Wild Growth", zone: Zone.Graveyard));
        Add(game, "Forest");
        Spend(game, "Unfinished Business", "{3}{W}{W}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, elk, growth));
        Assert.Equal("", Path(game, growth).Replace("Graveyard", "").Trim(','));
    }

    [Theory]
    [InlineData("Island|Swamp|Plains", "Shown,Tapped,Tapped")]
    [InlineData("Island|Swamp", "Tapped,Tapped")]
    public void Viewpoint_Synchronization_puts_two_lands_into_play_before_one_into_the_hand(string wants, string where)
    {
        var game = Open(new Do(wants));
        Stock(game, "Island;Swamp;Plains;Taiga");
        Spend(game, "Viewpoint Synchronization", "{4}{G}");
        Assert.Equal(("0: Forest,Island,Plains,Swamp ≤3", where, "1:0"), (Offers(game, "Search: "), string.Join(",", Fetched(game).Split(',').Select(x => x.Split(' ')[0]).Order()), Shuffles(game)));
    }

    [Theory]
    [InlineData("Assassin", true)]
    [InlineData("Elk", false)]
    public void Viewpoint_Synchronization_runs_freely_behind_an_Assassin(string type, bool cheaper)
    {
        var game = Open(new Do("Island"));
        Stock(game, "Island");
        var it = Add(game, "Viewpoint Synchronization", zone: Zone.Hand);
        var mine = Add(game, $"Mine 1/1 {type} {{B}}");
        Assert.Null(Way(game, it, "{2}{G}", "with freerunning"));
        Fight(game, [mine]);
        Begin(game, Step.Main2);
        Assert.Equal(cheaper, Way(game, it, "{2}{G}", "with freerunning") is not null);
        if (!cheaper) return;
        Spend(game, it, "{2}{G}", "with freerunning");
        Assert.Equal("Tapped Island", Fetched(game));
        Assert.Null(Way(game, Add(game, "Viewpoint Synchronization", zone: Zone.Hand), "{1}{G}", "with freerunning"));
    }

    [Theory]
    [InlineData("Cruel Fate", "{4}{U}", 5, Zone.Graveyard)]
    [InlineData("Sealed Fate", "{3}{U}{B}", 3, Zone.Exile)]
    public void A_fate_takes_one_of_the_top_cards_of_their_library(string name, string mana, int looks, Zone to)
    {
        var game = Open(new Do("P1|Cat"));
        var top = Stack(game, "Ape 1/1 {G};Bee 1/1 {G};Cat 1/1 {G};Dog 1/1 {G};Elk 1/1 {G};Fox 1/1 {G}", P1);
        Spend(game, name, mana, exact: false);
        Assert.Equal((to, "Ape,Bee,Dog,Elk,Fox", "0:0"), (In(game, top[2]), string.Join(",", OnTop(game, 5, P1).Split(',').Order()), Shuffles(game)));
        Assert.Contains(looks == 5 ? "[Ape,Bee,Cat,Dog,Elk ≤1]" : "[Ape,Bee,Cat ≤1]", Prompts(game));
        Assert.Equal(looks == 5 ? "Fox" : "Dog,Elk,Fox", string.Join(",", OnTop(game, 5, P1).Split(',').Skip(looks - 1)));
        Assert.Empty(Shown(game));
    }

    [Theory]
    [InlineData("P1|A|B|C|D|Cat", "E", 4)]
    [InlineData("P1|Cat", "A,B,C,D,E", 0)]
    public void Witness_the_Future_shuffles_a_graveyard_back_and_finds_a_card(string wants, string left, int back)
    {
        var game = Open(new Do(wants, few: true));
        Adds(game, "A:Instant {1};B:Instant {1};C:Instant {1};D:Instant {1};E:Instant {1}", P1, Zone.Graveyard);
        Add(game, "Own:Instant {1}", zone: Zone.Graveyard);
        Stack(game, "Ape 1/1 {G};Bee 1/1 {G};Cat 1/1 {G};Dog 1/1 {G};Elk 1/1 {G}");
        var before = Library(game, P1);
        Spend(game, "Witness the Future", "{2}{U}");
        Assert.Equal((left, before + back, "0:1"), (Grave(game, P1), Library(game, P1), Shuffles(game)));
        Assert.Equal(("Cat", "Elk", "Ape,Bee,Dog"), (InHand(game), OnTop(game, 1), AtBottom(game, 3)));
        Assert.Contains("[Ape,Bee,Cat,Dog ≤1]", Prompts(game));
    }

    [Fact]
    public void Reviving_Vapors_keeps_one_card_and_gains_its_mana_value()
    {
        var game = Open(new Do("Cat"));
        var top = Stack(game, "Ape 1/1 {G};Bee 1/1 {1}{G};Cat 1/1 {4}{G};Dog 1/1 {5}{G}");
        Spend(game, "Reviving Vapors", "{2}{W}{U}");
        Assert.Equal(("25:20", "Cat", "Ape,Bee,Reviving Vapors", "Dog"), (Lives(game), InHand(game), Grave(game), OnTop(game, 1)));
        Assert.Equal(top[..3].ToHashSet(), Shown(game));
    }

    [Theory]
    [InlineData("Enshrined Memories", "{4}{G}", 4, "Elk,Ox", "Opt,Taiga")]
    [InlineData("Enshrined Memories", "{2}{G}", 2, "Elk", "Opt")]
    [InlineData("Lair Delve", "{2}{G}", 2, "Elk", "Opt")]
    public void A_sorcery_takes_every_creature_of_the_top_cards(string name, string mana, int looks, string hand, string bottom)
    {
        var game = Open(new Do("Opt"));
        var top = Stack(game, "Elk 1/1 {G};Opt;Ox 2/2 {G};Taiga;Bee 1/1 {G}");
        Spend(game, name, mana, exact: false);
        Assert.Equal((hand, bottom, "0:0"), (InHand(game), AtBottom(game, bottom.Split(',').Length), Shuffles(game)));
        Assert.Equal(top[..looks].ToHashSet(), Shown(game));
        Assert.Equal(looks == 4 ? "Bee" : "Ox", OnTop(game, 1));
    }

    [Fact]
    public void Lair_Delve_takes_creatures_and_lands_alike()
    {
        var game = Open();
        Stack(game, "Elk 1/1 {G};Taiga;Ox 2/2 {G}");
        Spend(game, "Lair Delve", "{2}{G}");
        Assert.Equal(("Elk,Taiga", "Ox"), (InHand(game), OnTop(game, 1)));
    }

    [Theory]
    [InlineData("Island;Taiga;Opt;Elk 1/1 {G}", "Island,Opt,Taiga", "Elk")]
    [InlineData("Opt;Elk 1/1 {G}", "Opt", "Elk")]
    [InlineData("Island;Taiga", "Island,Taiga", "")]
    public void Treasure_Hunt_digs_for_a_nonland_card(string library, string hand, string next)
    {
        var game = Open();
        var top = Stack(game, library);
        Deplete(game, top.Length);
        Spend(game, "Treasure Hunt", "{1}{U}");
        Assert.Equal((hand, next), (InHand(game), OnTop(game, 1)));
        Assert.Equal(hand.Split(',').Length, Shown(game).Count);
    }

    [Theory]
    [InlineData("creature", "Elk,Golem", "Island,Opt")]
    [InlineData("artifact", "Golem", "Elk,Island,Opt")]
    [InlineData("land", "Island", "Elk,Golem,Opt")]
    public void Vigean_Intuition_keeps_the_cards_of_a_chosen_type(string type, string hand, string lost)
    {
        var game = Open(new Do(says: type));
        Stack(game, "Elk 1/1 {G};Golem:Artifact,Creature {3};Island;Opt;Bee 1/1 {G}");
        Spend(game, "Vigean Intuition", "{3}{G}{U}");
        Assert.Equal((hand, lost + ",Vigean Intuition", "Bee"), (InHand(game), Grave(game), OnTop(game, 1)));
    }

    [Theory]
    [InlineData(1, "{3}{G}", "Tapped Island,Tapped Taiga", "Elk")]
    [InlineData(2, "{3}{G}", "Untapped Island,Untapped Taiga", "Elk")]
    [InlineData(0, "{1}{G}", "Tapped Island", "")]
    public void Animists_Awakening_finds_lands_and_with_spell_mastery_untaps_them(int spells, string mana, string fetched, string bottom)
    {
        var game = Open();
        for (var i = 0; i < spells; i++) Add(game, i == 0 ? "Opt" : "Blaze", zone: Zone.Graveyard);
        Add(game, "Elk 1/1 {G}", zone: Zone.Graveyard);
        var old = Add(game, "Swamp");
        Stack(game, "Island;Elk 1/1 {G};Taiga;Plains");
        Spend(game, "Animist's Awakening", mana, exact: false);
        Assert.Equal((fetched, true), (Fetched(game), Tapped(game, old)));
        Assert.Equal(bottom == "" ? "Forest" : bottom, AtBottom(game, 1));
        Assert.Equal(mana[1] == '3' ? "Plains" : "Elk", OnTop(game, 1));
    }

    [Theory]
    [InlineData("Island|Taiga", "Tapped Island,Tapped Taiga")]
    [InlineData("Elk", "")]
    public void Through_the_Forest_Gate_puts_lands_among_twenty_cards_into_play(string wants, string fetched)
    {
        var game = Open(new Do(wants, few: true));
        Stack(game, "Elk 1/1 {G};Island;Taiga;" + string.Join(";", Enumerable.Repeat("Opt", 17)) + ";Swamp");
        Spend(game, "Through the Forest Gate", "{6}{G}{G}");
        Assert.Equal((fetched, "28:20", "1:0"), (Fetched(game), Lives(game), Shuffles(game)));
        Assert.Contains("[Island,Taiga ≤2]", Prompts(game));
    }

    [Theory]
    [InlineData("Elk|Island", "Untapped Elk,Untapped Island", "Opt,Ox,Relic")]
    [InlineData("none", "", "Elk,Island,Opt,Ox,Relic")]
    public void Genesis_Ultimatum_puts_permanents_into_play_and_the_rest_into_the_hand(string wants, string board, string hand)
    {
        var game = Open(new Do(wants, few: true));
        Stack(game, "Elk 1/1 {G};Island;Opt;Ox 2/2 {G};Relic:Artifact {1};Bee 1/1 {G}");
        var it = Spend(game, "Genesis Ultimatum", "{G}{G}{U}{U}{U}{R}{R}");
        Assert.Equal((hand, Zone.Exile, "Bee"), (InHand(game), In(game, it), OnTop(game, 1)));
        Assert.Equal(board, string.Join(",", Fetched(game).Split(',').Where(x => x.StartsWith("Untapped"))));
        Assert.Contains("[Elk,Island,Ox,Relic ≤4]", Prompts(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Time_Wipe_saves_a_creature_of_yours_and_destroys_the_others(bool any)
    {
        var game = Open(new Do("Saved"));
        var saved = any ? Adds(game, "Saved 1/1 {G};Mine 1/1 {G}") : [];
        var foe = Add(game, "Foe 1/1 {G}", P1);
        var relic = Add(game, "Relic:Artifact {1}");
        Spend(game, "Time Wipe", "{2}{W}{W}{U}");
        Assert.Equal((any ? "Hand,Graveyard" : "", "Graveyard,Battlefield"), (Zones(game, saved), Zones(game, foe, relic)));
    }

    [Theory]
    [InlineData("Island|Swamp|Taiga|Plains", "Graveyard Island,Graveyard Swamp,Tapped Plains,Tapped Taiga")]
    [InlineData("Island|Swamp", "Graveyard Island,Graveyard Swamp")]
    [InlineData("Island", "Graveyard Island")]
    public void Elemental_Teachings_let_an_opponent_bury_two_of_the_lands(string wants, string fetched)
    {
        var game = Open(new Do(wants), new Do("Island|Swamp"));
        Stock(game, "Island;Island;Swamp;Taiga;Plains;Mountain;Elk 1/1 {G}");
        Spend(game, "Elemental Teachings", "{4}{G}");
        Assert.Equal((fetched, "1:0", "0: Forest,Island,Mountain,Plains,Swamp,Taiga ≤4"), (Fetched(game), Shuffles(game), Offers(game, "Search: ")));
        Assert.Equal(wants.Split('|').Length, Shown(game).Count);
        if (wants.Length > 20) Assert.Contains("1: Island,Plains,Swamp,Taiga ≤2", Offers(game, ""));
    }

    [Theory]
    [InlineData("P1", "20:17")]
    [InlineData("Foe", "20:20")]
    public void Explosive_Revelation_burns_for_the_first_nonland_card(string target, string lives)
    {
        var game = Open(new Do(target));
        var foe = Add(game, "Foe 2/5 {G}", P1);
        var top = Stack(game, "Island;Taiga;Elk 1/1 {2}{G};Bee 1/1 {G}");
        Spend(game, "Explosive Revelation", "{3}{R}{R}");
        Assert.Equal((lives, target == "Foe" ? 3 : 0, "Elk", "Island,Taiga", "Bee"), (Lives(game), Damage(game, foe), InHand(game), AtBottom(game, 2), OnTop(game, 1)));
        Assert.Equal(top[..3].ToHashSet(), Shown(game));
    }

    [Theory]
    [InlineData("Elk 1/1 {G};Ox 2/2 {G};Opt;Island;Relic:Artifact {1}", "Ox", "Animal Magnetism,Elk,Island,Opt,Relic")]
    [InlineData("Opt;Opt;Opt;Island;Relic:Artifact {1}", "", "Animal Magnetism,Island,Opt,Opt,Opt,Relic")]
    public void Animal_Magnetism_gives_you_the_creature_an_opponent_picks(string library, string board, string grave)
    {
        var game = Open(new Do("Elk"), new Do("Ox"));
        Stack(game, library + ";Bee 1/1 {G}");
        Spend(game, "Animal Magnetism", "{4}{G}");
        Assert.Equal((board, grave, "Bee"), (Board(game), Grave(game), OnTop(game, 1)));
        if (board != "") Assert.Contains("1: Elk,Ox ≤1", Offers(game, ""));
    }

    [Fact]
    public void Murmurs_from_Beyond_lose_the_card_an_opponent_picks()
    {
        var game = Open(new Do("Elk"), new Do("Opt"));
        var top = Stack(game, "Elk 1/1 {G};Opt;Island;Bee 1/1 {G}");
        Spend(game, "Murmurs from Beyond", "{2}{U}");
        Assert.Equal(("Elk,Island", "Murmurs from Beyond,Opt", "Bee"), (InHand(game), Grave(game), OnTop(game, 1)));
        Assert.Contains("1: Elk,Island,Opt ≤1", Offers(game, ""));
        Assert.Equal(top[..3].ToHashSet(), Shown(game));
    }

    [Theory]
    [InlineData(Zone.Library, true, "1:0")]
    [InlineData(Zone.Graveyard, true, "0:0")]
    [InlineData(Zone.Library, false, "0:0")]
    public void Dovins_Dismissal_sends_a_tapped_creature_back_and_finds_Dovin(Zone where, bool searches, string shuffles)
    {
        var game = Open(new Do("Foe|Dovin, Architect of Law", no: "library too", yes: searches));
        var foe = Add(game, "Foe 2/2 {G}", P1);
        Add(game, "Fresh 2/2 {G}", P1);
        game.Tap(foe);
        var dovin = Add(game, "Dovin, Architect of Law", zone: where);
        Spend(game, "Dovin's Dismissal", "{2}{W}{U}");
        Assert.Equal(("Foe", searches ? Zone.Hand : where, shuffles), (OnTop(game, 1, P1), In(game, dovin), Shuffles(game)));
        Assert.Contains("[Foe ≤1]", Prompts(game));
        Assert.Equal(searches, Shown(game).Contains(dovin));
    }

    [Fact]
    public void Dovins_Dismissal_needs_no_target()
    {
        var game = Open(new Do("Dovin, Architect of Law"));
        var (foe, dovin) = (Add(game, "Foe 2/2 {G}", P1), Add(game, "Dovin, Architect of Law", zone: Zone.Library));
        Spend(game, "Dovin's Dismissal", "{2}{W}{U}");
        Assert.Equal("Battlefield,Hand", Zones(game, foe, dovin));
    }

    [Theory]
    [InlineData("{1}{W}", null, "Shown Ship", Zone.Graveyard)]
    [InlineData("{4}{W}{W}{W}", "with flashback", "Untapped Ship", Zone.Exile)]
    public void From_Father_to_Son_finds_a_Vehicle(string mana, string way, string fetched, Zone after)
    {
        var game = Open(new Do("Ship"));
        Stock(game, "Ship:Artifact/Vehicle {3};Relic:Artifact {1}");
        var it = Spend(game, Add(game, "From Father to Son", zone: way is null ? Zone.Hand : Zone.Graveyard), mana, way);
        Assert.Equal(("0: Ship ≤1", fetched, "1:0", after), (Offers(game, "Search: "), Fetched(game), Shuffles(game), In(game, it)));
    }

    [Theory]
    [InlineData("P1", "20:18", 0, 2, "1:0", Zone.Library)]
    [InlineData("P0", "18:20", 2, 0, "0:0", Zone.Graveyard)]
    public void Chandras_Flame_Wave_burns_a_player_with_all_creatures_and_finds_Chandra(string target, string lives, int mine, int theirs, string shuffles, Zone where)
    {
        var game = Open(new Do(target + "|Chandra, Flame's Fury", no: "library too"));
        var (elk, ox, bee) = (Add(game, "Mine 1/4 {G}"), Add(game, "Foe 1/4 {G}", P1), Add(game, "Bee 1/4 {G}", P1));
        var chandra = Add(game, "Chandra, Flame's Fury", zone: where);
        Spend(game, "Chandra's Flame Wave", "{3}{R}{R}");
        Assert.Equal((lives, mine, theirs, theirs, Zone.Hand, shuffles), (Lives(game), Damage(game, elk), Damage(game, ox), Damage(game, bee), In(game, chandra), Shuffles(game)));
    }

    [Theory]
    [InlineData("Ape 1/1 {4}{G};Bee 1/1 {2}{G}", true, "Elk,Forest,Island,Taiga ≤1", "Shown Elk", "Ape,Bee")]
    [InlineData("Ape 1/1 {4}{G};Bee 1/1 {2}{G}", false, "Forest,Island ≤1", "Shown Island", "")]
    [InlineData("Ape 1/1 {4}{G};Bee 1/1 {1}{G}", true, "Forest,Island ≤1", "Shown Island", "")]
    public void Analyze_the_Pollen_finds_more_with_evidence(string buried, bool collects, string offers, string fetched, string exiled)
    {
        var game = Open(new Do("Elk|Island", yes: collects));
        Adds(game, buried, zone: Zone.Graveyard);
        Stock(game, "Elk 1/1 {G};Island;Taiga;Opt");
        Spend(game, "Analyze the Pollen", "{G}");
        Assert.Equal(("0: " + offers, fetched, "1:0", exiled), (Offers(game, "Search: "), Fetched(game), Shuffles(game), Exiled(game)));
    }

    [Theory]
    [InlineData("Elk|Island", "Shown Elk,Tapped Island", "Opt,Ox,Relic")]
    [InlineData("Elk|Ox", "Shown Elk,Shown Ox", "Island,Opt,Relic")]
    [InlineData("none", "", "Elk,Island,Opt,Ox,Relic")]
    public void Zimones_Experiment_sorts_two_creatures_and_lands(string wants, string fetched, string bottom)
    {
        var game = Open(new Do(wants, few: true));
        Stack(game, "Elk 1/1 {G};Island;Opt;Ox 2/2 {G};Relic:Artifact {1};Bee 1/1 {G}");
        Spend(game, "Zimone's Experiment", "{3}{G}");
        Assert.Equal((fetched, bottom, "Bee", "0:0"), (Fetched(game), AtBottom(game, bottom.Split(',').Length), OnTop(game, 1), Shuffles(game)));
        Assert.Contains("[Elk,Island,Ox ≤2]", Prompts(game));
        Assert.Equal(fetched == "" ? 0 : 2, Shown(game).Count);
    }

    // ---- Graveyards ----

    [Fact]
    public void Nurgles_Conscription_takes_a_dead_creature_and_exiles_the_rest()
    {
        var game = Open(new Do("Elk"));
        var elk = Add(game, "Elk 1/1 {G}", P1, Zone.Graveyard);
        Adds(game, "Ox 2/2 {G};Opt", P1, Zone.Graveyard);
        Add(game, "Ape 1/1 {G}", zone: Zone.Graveyard);
        Spend(game, "Nurgle's Conscription", "{4}{B}");
        Assert.Equal((Zone.Battlefield, P0, true), (In(game, elk), Whose(game, elk), Tapped(game, elk)));
        Assert.Equal(("Opt,Ox", "", "Ape,Nurgle's Conscription"), (Exiled(game, P1), Grave(game, P1), Grave(game)));
        Assert.Contains("[Elk,Ox ≤1]", Prompts(game));
    }

    [Fact]
    public void Blood_for_Bones_trades_a_creature_for_two_from_the_graveyard()
    {
        var game = Open(new Do("Mine|Elk"));
        Adds(game, "Elk 1/1 {G};Opt", zone: Zone.Graveyard);
        var it = Add(game, "Blood for Bones", zone: Zone.Hand);
        Assert.Null(Way(game, it, "{3}{B}"));
        Add(game, "Mine 1/1 {G}");
        Spend(game, it, "{3}{B}", settle: false);
        Assert.Equal("Elk,Mine,Opt", Grave(game));
        Settle(game);
        Assert.Equal(("Mine", "Elk", "Blood for Bones,Opt"), (Board(game), InHand(game), Grave(game)));
    }

    [Fact]
    public void Zombie_Apocalypse_raises_all_Zombies_tapped_and_destroys_Humans()
    {
        var game = Open();
        var dead = Adds(game, "A 1/1 Zombie {B};B 1/1 Zombie,Human {B};C 1/1 Human {W};D:Instant {1}", zone: Zone.Graveyard);
        Add(game, "E 1/1 Zombie {B}", P1, Zone.Graveyard);
        var (human, ox, foe) = (Add(game, "Man 1/1 Human {W}"), Add(game, "Ox 1/1 {W}"), Add(game, "Foe 1/1 Human,Elf {W}", P1));
        Spend(game, "Zombie Apocalypse", "{3}{B}{B}{B}");
        Assert.Equal(("A,Ox", true, "E,Foe"), (Board(game), Tapped(game, dead[0]), Grave(game, P1)));
        Assert.Equal(("Battlefield,Graveyard", "Battlefield,Graveyard", "Graveyard,Battlefield,Graveyard"), (Zones(game, dead[..2]), Path(game, dead[1]), Zones(game, human, ox, foe)));
    }

    [Fact]
    public void Cruel_Ultimatum_does_everything_in_order()
    {
        var game = Open(new Do("P1|Elk"), new Do("Lent|A|B|C"));
        Adds(game, "Ox 1/1 {G};Opt", zone: Zone.Graveyard);
        Give(game, Add(game, "Lent 1/1 {G}"), P1);
        Add(game, "Foe 1/1 {G}", P1);
        Adds(game, "A:Instant {1};B:Instant {1};C:Instant {1};D:Instant {1}", P1, Zone.Hand);
        Wants(game, new Do("P1|Lent"));
        Spend(game, "Cruel Ultimatum", "{U}{U}{B}{B}{B}{R}{R}");
        Assert.Equal(("25:15", "D", "A,B,C", "Foe"), (Lives(game), InHand(game, P1), Grave(game, P1), Board(game, P1)));
        Assert.Equal(("Forest,Forest,Forest,Lent", "Cruel Ultimatum,Opt,Ox"), (InHand(game), Grave(game)));
    }

    [Theory]
    [InlineData(true, "Elk,Ox", "Ape")]
    [InlineData(false, "Ox", "")]
    public void Incarnation_Technique_is_copied_for_both_players(bool demonstrates, string mine, string theirs)
    {
        var game = Open(new Do("Ox|Elk|P1", yes: demonstrates), new Do("Ape"));
        Add(game, "Elk 1/1 {G}", zone: Zone.Graveyard);
        Stack(game, "Ox 1/1 {G};Opt;Opt;Opt;Opt");
        Stack(game, "Ape 1/1 {G};Opt;Opt;Opt;Opt", P1);
        Spend(game, "Incarnation Technique", "{4}{B}");
        Assert.Equal((mine, theirs), (Board(game), Board(game, P1)));
        Assert.Equal((demonstrates ? 35 : 40, demonstrates ? 40 : 45), (Library(game), Library(game, P1)));
    }

    [Fact]
    public void Charnel_Serenade_returns_a_creature_for_one_more_life_and_waits_in_exile()
    {
        var game = Open(new Do("Ox|Elk"));
        Add(game, "Elk 1/1 {G}", zone: Zone.Graveyard);
        Stack(game, "Ox 1/1 {G};Opt;Opt;Bee 1/1 {G}");
        var it = Spend(game, "Charnel Serenade", "{4}{B}{B}");
        var ox = game.State.Battlefield.Single();
        Assert.Equal(("Ox", 1, Zone.Exile, 3), (ox.Card.Name, Counters(game, ox.Id, "finality"), In(game, it), Counters(game, it, "time")));
        Assert.Contains("surveil", Prompts(game), StringComparison.OrdinalIgnoreCase);
        Dies(game, ox.Id);
        Assert.Equal(Zone.Exile, In(game, ox.Id));
        for (var left = 2; left >= 0; left--)
        {
            Turn(game, P1);
            Turn(game, P0, Step.Upkeep);
            if (left > 0) Assert.Equal((Zone.Exile, left), (In(game, it), Counters(game, it, "time")));
        }
        Assert.Equal(("Elk", Zone.Exile, 3), (Board(game), In(game, it), Counters(game, it, "time")));
    }

    [Fact]
    public void Charnel_Serenade_can_be_suspended()
    {
        var game = Open();
        var it = Add(game, "Charnel Serenade", zone: Zone.Hand);
        Spend(game, it, "{2}{B}", "suspend");
        Assert.Equal((Zone.Exile, 3, 0), (In(game, it), Counters(game, it, "time"), game.State.Stack.Count));
    }

    [Theory]
    [InlineData("{2}{U}", null, "Opt", Zone.Graveyard)]
    [InlineData("{5}{U}{U}", "with flashback", "Blaze", Zone.Exile)]
    public void Inspiration_from_Beyond_mills_three_and_returns_an_instant_or_sorcery(string mana, string way, string taken, Zone after)
    {
        var game = Open(new Do(taken));
        Adds(game, "Blaze;Elk 1/1 {G}", zone: Zone.Graveyard);
        Stack(game, "Opt;Island;Ox 1/1 {G};Bee 1/1 {G}");
        var it = Spend(game, Add(game, "Inspiration from Beyond", zone: way is null ? Zone.Hand : Zone.Graveyard), mana, way);
        Assert.Equal((taken, "Bee", after), (InHand(game), OnTop(game, 1), In(game, it)));
        Assert.Contains("[Blaze,Opt ≤1]", Prompts(game));
        Assert.Contains("Island", Grave(game));
    }

    [Fact]
    public void Amass_the_Components_draws_three_and_puts_one_card_under_the_library()
    {
        var game = Open(new Do("Old"));
        Add(game, "Old:Instant {1}", zone: Zone.Hand);
        Stack(game, "A:Instant {1};B:Instant {1};C:Instant {1};D:Instant {1}");
        Spend(game, "Amass the Components", "{3}{U}");
        Assert.Equal(("A,B,C", "Old", "D"), (InHand(game), AtBottom(game, 1), OnTop(game, 1)));
        Assert.Contains("[A,B,C,Old ≤1]", Prompts(game));
    }

    [Theory]
    [InlineData("A:Instant {1};B:Instant {1};C:Instant {1};D:Instant {1};E:Instant {1};F:Instant {1};Stomping Slabs;G:Instant {1}", "20:13")]
    [InlineData("A:Instant {1};B:Instant {1};C:Instant {1};D:Instant {1};E:Instant {1};F:Instant {1};G:Instant {1};Stomping Slabs", "20:20")]
    public void Stomping_Slabs_burns_only_when_another_is_among_seven_cards(string library, string lives)
    {
        var game = Open(new Do("P1"));
        var top = Stack(game, library);
        Spend(game, "Stomping Slabs", "{2}{R}");
        Assert.Equal((lives, Names(game, [top[7]]), Sorted(game, top[..7])), (Lives(game), OnTop(game, 1), AtBottom(game, 7)));
        Assert.Equal(top[..7].ToHashSet(), Shown(game));
    }

    [Fact]
    public void Lifes_Finale_destroys_all_creatures_and_buries_three_more()
    {
        var game = Open(new Do("P1|Ape|Bee|Cat"));
        var dead = new[] { Add(game, "Mine 1/1 {G}"), Add(game, "Foe 1/1 {G}", P1) };
        Stock(game, "Ape 1/1 {G};Bee 1/1 {G};Cat 1/1 {G};Dog 1/1 {G};Opt", P1);
        Spend(game, "Life's Finale", "{4}{B}{B}");
        Assert.Equal(("Graveyard,Graveyard", "Ape,Bee,Cat,Foe", "0:1", "0: Ape,Bee,Cat,Dog ≤3"), (Zones(game, dead), Grave(game, P1), Shuffles(game), Offers(game, "Search: ")));
    }

    [Theory]
    [InlineData("P0", "1:0")]
    [InlineData("P1", "0:1")]
    public void Quiet_Speculation_buries_three_cards_with_flashback(string target, string shuffles)
    {
        var game = Open(new Do(target + "|Think Twice|Tracker's Instincts|Daydream"));
        foreach (var who in new[] { P0, P1 }) Stock(game, "Think Twice;Tracker's Instincts;Daydream;Hallowed Respite;Opt;Elk 1/1 {G}", who);
        Spend(game, "Quiet Speculation", "{1}{U}");
        var (theirs, others) = target == "P0" ? (P0, P1) : (P1, P0);
        Assert.Equal(("Daydream,Think Twice,Tracker's Instincts", "", shuffles, "0: Daydream,Hallowed Respite,Think Twice,Tracker's Instincts ≤3"),
            (Grave(game, theirs).Replace("Quiet Speculation,", ""), Grave(game, others).Replace("Quiet Speculation", ""), Shuffles(game), Offers(game, "Search: ")));
    }

    // ---- Exiled and returned ----

    /// <summary>A permanent of a player that is tapped and has a counter, so that it shows whether it came back anew.</summary>
    static ObjectId Worn(Game game, string what, PlayerId? owner = null, PlayerId? controller = null)
    {
        var id = Add(game, what, owner);
        if (controller is { } holder) Give(game, id, holder);
        Count(game, id, "charge", 1);
        game.Tap(id);
        return id;
    }

    /// <summary>"fresh P0 +1": an untapped permanent without old counters, whose it is, and its +1/+1 counters; "worn" when it never left.</summary>
    static string State(Game game, ObjectId id) => In(game, id) != Zone.Battlefield ? In(game, id).ToString()
        : $"{(Counters(game, id, "charge") > 0 ? "worn" : Path(game, id).EndsWith("Exile,Battlefield") ? Tapped(game, id) ? "tapped" : "fresh" : "other")} P{Whose(game, id).Value} +{Counters(game, id)}";

    [Theory]
    [InlineData("Displace", "{2}{U}", "Elk 1/1 {G}", "Ox 2/2 {G}", "fresh P0 +0", "fresh P1 +0", "Elk,Mine,Ox ≤2")]
    [InlineData("Ghostly Flicker", "{2}{U}", "Elk 1/1 {G}", "Ox 2/2 {G}", "fresh P0 +0", "fresh P0 +0", "Elk,Island,Mine,Ox,Relic ≤2")]
    [InlineData("Ghostly Flicker", "{2}{U}", "Island", "Relic:Artifact {1}", "fresh P0 +0", "fresh P0 +0", "Island,Mine,Relic ≤2")]
    public void An_instant_flickers_two_permanents_you_control(string name, string cost, string own, string lent, string first, string second, string offers)
    {
        var (one, two) = (own.Split(' ')[0], lent.Split(' ', ':')[0]);
        var game = Open(new Do($"{one}|{two}"));
        ObjectId[] ids = [Worn(game, own), Worn(game, lent, P1, P0)];
        Add(game, "Mine 1/1 {G}");
        if (own.StartsWith("Elk")) Adds(game, "Relic:Artifact {1};Island");
        Adds(game, "Foe 1/1 {G};Aura:Enchantment {1}", P1);
        Spend(game, name, cost);
        Assert.Equal((first, second), (State(game, ids[0]), State(game, ids[1])));
        Assert.Contains($"[{offers}]", Prompts(game));
    }

    [Fact]
    public void Ghostly_Flicker_wants_two_targets()
    {
        var game = Open();
        var it = Add(game, "Ghostly Flicker", zone: Zone.Hand);
        Add(game, "Mine 1/1 {G}");
        Assert.Null(Way(game, it, "{2}{U}"));
        Add(game, "Relic:Artifact {1}");
        Assert.NotNull(Way(game, it, "{2}{U}"));
    }

    [Fact]
    public void Displace_loses_a_token_for_good()
    {
        var game = Open(new Do("Ape|Elk"));
        var token = Put(game, Any("Ape 2/2 {G}") with { IsToken = true }, P0);
        var elk = Worn(game, "Elk 1/1 {G}");
        Spend(game, "Displace", "{2}{U}");
        Assert.Equal(("fresh P0 +0", "Elk"), (State(game, elk), Board(game)));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == token);
    }

    [Fact]
    public void Skycoach_Conductor_flickers_a_creature_that_is_no_Pilot()
    {
        var game = Open(new Do("Elk"));
        var (elk, pilot) = (Worn(game, "Elk 1/1 {G}", P1, P0), Worn(game, "Ace 1/1 Pilot {G}"));
        Turn(game, P1);
        var it = Spend(game, "Skycoach Conductor // All Aboard", "{2}{U}");
        Assert.Equal(("2/3", true, true, true, true), (PT(game, it), Has(game, it, "Flash"), Has(game, it, "Flying"), Has(game, it, "Vigilance"), Game.IsPrepared(game.State.Object(it))));
        Spend(game, it, "{U}", "a copy of its spell");
        Assert.Equal(("fresh P1 +0", "worn P0 +0", false), (State(game, elk), State(game, pilot), Game.IsPrepared(game.State.Object(it))));
        Assert.Contains("[Elk ≤1]", Prompts(game));
    }

    [Theory]
    [InlineData("Daydream", "{W}", null, "Elk 1/1 {G}", false, "fresh P0 +1", "Elk ≤1")]
    [InlineData("Daydream", "{2}{W}", "with flashback", "Elk 1/1 {G}", true, "fresh P1 +1", "Elk ≤1")]
    [InlineData("Spaceshift", "{1}{U}", null, "Relic:Artifact {1}", true, "fresh P1 +1", "Foe,Relic ≤1")]
    [InlineData("Spaceshift", "{1}{U}", null, "Elk 1/1 {G}", false, "fresh P0 +1", "Elk,Foe ≤1")]
    [InlineData("Planar Incision", "{1}{U}", null, "Relic:Artifact {1}", false, "fresh P0 +1", "Foe,Relic ≤1")]
    [InlineData("Planar Incision", "{1}{U}", null, "Elk 1/1 {G}", true, "fresh P1 +1", "Elk,Foe ≤1")]
    [InlineData("Scrollshift", "{2}{W}", null, "Relic:Artifact {1}", true, "fresh P1 +0", "Relic ≤1")]
    [InlineData("Scrollshift", "{2}{W}", null, "Rite:Enchantment {1}", false, "fresh P0 +0", "Rite ≤1")]
    [InlineData("Scrollshift", "{2}{W}", null, "Elk 1/1 {G}", false, "fresh P0 +0", "Elk ≤1")]
    [InlineData("Flicker of Fate", "{1}{W}", null, "Rite:Enchantment {1}", true, "fresh P1 +0", "Foe,Rite ≤1")]
    [InlineData("Flicker of Fate", "{1}{W}", null, "Elk 1/1 {G}", false, "fresh P0 +0", "Elk,Foe ≤1")]
    [InlineData("Hallowed Respite", "{W}{U}", null, "Elk 1/1 {G}", false, "fresh P0 +1", "Elk,Foe ≤1")]
    [InlineData("Hallowed Respite", "{1}{W}{U}", "with flashback", "Elk 1/1 {G}", true, "tapped P1 +0", "Elk,Foe ≤1")]
    public void A_spell_flickers_one_permanent(string name, string cost, string way, string what, bool lent, string after, string offers)
    {
        var target = what.Split(' ', ':')[0];
        var game = Open(new Do(target));
        var id = Worn(game, what, lent ? P1 : P0, lent ? P0 : null);
        Adds(game, "Foe 1/1 {G};Chief:Legendary,Enchantment {G};Walker:Planeswalker {3}", P1);
        game.MoveToZone(game.State.Battlefield.Single(x => x.Card.Name == "Chief").Id, Zone.Exile);
        Add(game, "Island");
        var it = Spend(game, Add(game, name, zone: way is null ? Zone.Hand : Zone.Graveyard), cost, way);
        Assert.Equal((after, way is null ? Zone.Graveyard : Zone.Exile, name == "Scrollshift" ? 1 : 0), (State(game, id), In(game, it), Hand(game)));
        Assert.Contains($"[{offers}]", Prompts(game));
    }

    [Fact]
    public void Hallowed_Respite_cannot_aim_at_a_legendary_creature()
    {
        var game = Open();
        Add(game, "Hero:Legendary,Creature {W}", P1);
        Assert.Null(Way(game, Add(game, "Hallowed Respite", zone: Zone.Hand), "{W}{U}"));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Scrollshift_draws_without_a_target_but_not_for_one_that_left(bool aimed, int drawn)
    {
        var game = Open(new Do("Elk"));
        ObjectId[] elk = aimed ? [Add(game, "Elk 1/1 {G}")] : [];
        Spend(game, "Scrollshift", "{2}{W}", settle: false);
        foreach (var id in elk) game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Lake_town_Mariners_go_fishing_and_come_back()
    {
        var game = Open(new Do("Elk|Island"));
        ObjectId[] ids = [Worn(game, "Elk 1/1 {G}", P1, P0), Worn(game, "Island")];
        Adds(game, "Mine 1/1 {G};Relic:Artifact {1}");
        Add(game, "Foe 1/1 {G}", P1);
        var it = Spend(game, "Lake-town Mariners // Gone Fishing", "{3}{U}", "back");
        Assert.Equal(("fresh P1 +0", "fresh P0 +0", Zone.Exile), (State(game, ids[0]), State(game, ids[1]), In(game, it)));
        Assert.Contains("[Elk,Island,Mine ≤2]", Prompts(game));
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) game.Tap(land.Id);
        Spend(game, it, "{4}{U}{U}");
        Assert.Equal(("6/5", true), (PT(game, it), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("{1}{B}{B}", true, Zone.Battlefield)]
    [InlineData("{3}{B}{B}", true, Zone.Graveyard)]
    [InlineData("{3}{B}{B}", false, Zone.Battlefield)]
    public void Lake_town_Mariners_are_warded(string mana, bool pays, Zone after)
    {
        var game = Open(second: new Do("Lake-town Mariners", yes: pays));
        var it = Add(game, "Lake-town Mariners // Gone Fishing");
        var murder = Add(game, "Murder", P1, Zone.Hand);
        Pool(game, mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == murder), P1);
        Settle(game);
        Assert.Equal((after, Zone.Graveyard), (In(game, it), In(game, murder)));
    }

    [Theory]
    [InlineData("{2}{W}", 1)]
    [InlineData("{2}{2}{2}{W}", 3)]
    public void Another_Round_flickers_your_creatures_X_times_more(string mana, int times)
    {
        var game = Open(new Do("Elvish Visionary|Lent"));
        var (elf, lent) = (Add(game, "Elvish Visionary"), Worn(game, "Lent 1/1 {G}", P1, P0));
        var still = Worn(game, "Mine 1/1 {G}");
        var foe = Worn(game, "Foe 1/1 {G}", P1);
        var before = Hand(game);
        var it = Spend(game, "Another Round", mana, exact: false);
        Assert.Equal((times, "fresh P1 +0", "worn P0 +0", "worn P1 +0"), (Hand(game) - before, State(game, lent), State(game, still), State(game, foe)));
        Assert.Equal((times, 1), (Path(game, elf).Split("Exile").Length - 1, Path(game, lent).Split("Exile").Length - 1));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Slip_On_the_Ring_returns_a_creature_you_own_to_you(bool stolen)
    {
        var game = Open(new Do("Elk"));
        var elk = Worn(game, "Elk 1/1 {G}", P0, stolen ? P1 : null);
        Give(game, Add(game, "Borrowed 1/1 {G}", P1), P0);
        Spend(game, "Slip On the Ring", "{1}{W}");
        Assert.Equal("fresh P0 +0", State(game, elk));
        Assert.Contains("[Elk ≤1]", Prompts(game));
        Assert.Contains("Legendary", Now(game, elk).Supertypes);
    }

    // ---- Other players' libraries and hands ----

    [Fact]
    public void Acquire_takes_an_artifact_from_an_opponents_library()
    {
        var game = Open(new Do("P1|Relic"));
        foreach (var who in new[] { P0, P1 }) Stock(game, "Relic:Artifact {5};Golem:Artifact,Creature {3};Opt", who);
        Spend(game, "Acquire", "{3}{U}{U}");
        Assert.Equal(("0: Golem,Relic ≤1", "Untapped Relic", "0:1", "Relic", P1), (Offers(game, "Search: "), Fetched(game), Shuffles(game), Board(game), game.State.Battlefield.Single().Owner));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Bamboozle_buries_two_of_a_players_four_top_cards(string target)
    {
        var game = Open(new Do(target + "|Bee|Dog"));
        var (who, other) = target == "P0" ? (P0, P1) : (P1, P0);
        var top = Stack(game, "Ape 1/1 {G};Bee 1/1 {G};Cat 1/1 {G};Dog 1/1 {G};Elk 1/1 {G}", who);
        Spend(game, "Bamboozle", "{2}{U}");
        Assert.Equal(("Graveyard,Graveyard", "Ape,Cat", "Elk"), (Zones(game, top[1], top[3]), string.Join(",", OnTop(game, 2, who).Split(',').Order()), OnTop(game, 3, who).Split(',')[2]));
        Assert.Equal(40, Library(game, other));
        Assert.Contains("0: Ape,Bee,Cat,Dog ≤2", Offers(game, ""));
        Assert.Equal(top[..4].ToHashSet(), Shown(game));
    }

    [Fact]
    public void Scouting_Trek_stacks_basic_lands_on_top()
    {
        var game = Open(new Do("Island|Swamp"));
        var lands = Stock(game, "Island;Swamp;Swamp;Taiga;Opt");
        Spend(game, "Scouting Trek", "{1}{G}");
        Assert.Equal(("Island,Swamp,Swamp", "1:0", 0), (string.Join(",", OnTop(game, 3).Split(',').Order()), Shuffles(game), Hand(game)));
        Assert.Equal(lands[..3].ToHashSet(), Shown(game));
    }

    [Fact]
    public void Hanabi_Blast_burns_and_returns_for_a_card_at_random()
    {
        var game = Open(new Do("P1"));
        Adds(game, "A:Instant {1};B:Instant {1}", zone: Zone.Hand);
        var it = Spend(game, "Hanabi Blast", "{1}{R}{R}");
        Assert.Equal(("20:18", 2, 1), (Lives(game), Hand(game), game.State.Player(P0).Graveyard.Count));
        Assert.Contains("Hand", Path(game, it));
        Assert.DoesNotContain("iscard", Prompts(game));
    }

    [Theory]
    [InlineData("Dust|Opt|Blaze", "Blaze,Opt", "Dust,Elk,Fork")]
    [InlineData("Dust|Blaze", "Blaze", "Dust,Elk,Fork,Opt")]
    [InlineData("Dust", "", "Blaze,Dust,Elk,Fork,Opt")]
    public void Shreds_of_Sanity_returns_an_instant_and_a_sorcery(string wants, string hand, string grave)
    {
        var game = Open(new Do(wants, few: true));
        Adds(game, "Opt;Fork;Blaze;Elk 1/1 {G}", zone: Zone.Graveyard);
        Add(game, "Dust:Artifact {1}", zone: Zone.Hand);
        var it = Spend(game, "Shreds of Sanity", "{2}{R}");
        Assert.Equal((hand, grave, Zone.Exile), (InHand(game), Grave(game), In(game, it)));
        Assert.Contains("[Fork,Opt ≤1]", Prompts(game));
        Assert.Contains("[Blaze ≤1]", Prompts(game));
    }

    [Theory]
    [InlineData("Painful Memories", "{1}{B}", "Bee", "Ape,Cat", "", 1)]
    [InlineData("Agonizing Memories", "{2}{B}{B}", "Ape,Bee", "Cat", "", 2)]
    [InlineData("Extortion", "{3}{B}{B}", "", "Cat", "Ape,Bee", 0)]
    [InlineData("Mind Warp", "{2}{3}{B}", "", "Cat", "Ape,Bee", 0)]
    [InlineData("Mind Warp", "{1}{3}{B}", "", "Ape,Cat", "Bee", 0)]
    public void You_choose_cards_of_an_opponents_hand(string name, string mana, string top, string hand, string lost, int stacked)
    {
        var game = Open(new Do("P1|Bee|Ape"));
        Adds(game, "Ape 1/1 {G};Bee:Artifact {1};Cat 1/1 {G}", P1, Zone.Hand);
        Spend(game, name, mana, exact: !name.StartsWith("Mind"));
        Assert.Equal((hand, lost, top), (InHand(game, P1), Grave(game, P1), stacked == 0 ? "" : string.Join(",", OnTop(game, stacked, P1).Split(',').Order())));
        Assert.Contains($"0: Ape,Bee,Cat ≤{Math.Max(1, (top + lost).Split(',').Length)}", Offers(game, ""));
        Assert.Empty(Shown(game));
        Assert.Equal("0:0", Shuffles(game));
    }

    [Fact]
    public void Extortion_may_take_fewer_cards()
    {
        var game = Open(new Do("P1|Bee"));
        Adds(game, "Ape 1/1 {G};Bee:Artifact {1};Cat 1/1 {G}", P1, Zone.Hand);
        Spend(game, "Extortion", "{3}{B}{B}");
        Assert.Equal(("Ape,Cat", "Bee"), (InHand(game, P1), Grave(game, P1)));
    }

    [Theory]
    [InlineData("Ox", "Ox ≤1", "Ape,Bee", "Ox")]
    public void Appetite_for_Brains_exiles_a_dear_card(string wants, string offers, string hand, string exiled)
    {
        var game = Open(new Do("P1|" + wants));
        var cards = Adds(game, "Ape 1/1 {2}{G};Bee:Artifact {1};Ox 1/1 {3}{G}", P1, Zone.Hand);
        Spend(game, "Appetite for Brains", "{B}");
        Assert.Equal((hand, exiled), (InHand(game, P1), Exiled(game, P1)));
        Assert.Contains($"0: {offers}", Offers(game, ""));
        Assert.Equal(cards.ToHashSet(), Shown(game));
    }

    [Fact]
    public void Appetite_for_Brains_takes_nothing_cheap()
    {
        var game = Open(new Do("P1"));
        Adds(game, "Ape 1/1 {2}{G};Blaze", P1, Zone.Hand);
        Spend(game, "Appetite for Brains", "{B}");
        Assert.Equal(("Ape,Blaze", ""), (InHand(game, P1), Exiled(game, P1)));
    }

    // ---- Siblings of what was mended ----

    [Fact]
    public void Truth_or_Tale_puts_all_but_the_card_taken_on_the_bottom()
    {
        var game = Open(new Do("Cat"), new Do());
        Stack(game, "Ape 1/1 {G};Bee 1/1 {G};Cat 1/1 {G};Dog 1/1 {G};Elk 1/1 {G};Fox 1/1 {G}");
        Spend(game, "Truth or Tale", "{1}{U}");
        Assert.Equal((1, "Fox"), (Hand(game), OnTop(game, 1)));
        Assert.Equal("Ape,Bee,Cat,Dog,Elk", string.Join(",", (InHand(game) + "," + AtBottom(game, 4)).Split(',').Order()));
    }

    [Theory]
    [InlineData("Bribery", "{3}{U}{U}", "Elk 1/1 {G};Opt")]
    [InlineData("Conflux", "{3}{W}{U}{B}{R}{G}", "Elk 1/1 {G};Dog 1/1 {W};Opt;Blaze;Rat 1/1 {B}")]
    [InlineData("Nissa's Pilgrimage", "{2}{G}", "Elk 1/1 {G}")]
    [InlineData("Diabolic Tutor", "{2}{B}{B}", "Elk 1/1 {G}")]
    [InlineData("Primal Growth", "{2}{G}", "Elk 1/1 {G}")]
    [InlineData("Grow from the Ashes", "{2}{G}", "Elk 1/1 {G}")]
    [InlineData("Infernal Tutor", "{1}{B}", "Elk 1/1 {G}")]
    public void A_search_shuffles_a_library_once(string name, string cost, string stock)
    {
        var game = Open(new Do("P1|Elk|Dog|Opt|Blaze|Rat|Forest"), new Do());
        Add(game, "Cosi's Trickster", P1);
        Add(game, "Cosi's Trickster");
        Stock(game, stock);
        Stock(game, stock, P1);
        Spend(game, name, cost);
        Assert.Equal(name == "Bribery" ? "0:1" : "1:0", Shuffles(game));
        var grown = game.State.Battlefield.Single(x => x.Card.Name == "Cosi's Trickster" && x.Controller == (name == "Bribery" ? P0 : P1));
        Assert.Equal(1, Counters(game, grown.Id));
    }
}
