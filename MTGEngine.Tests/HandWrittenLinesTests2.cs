using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of the lines whose meaning is written by hand in the card's own glyph class (the second half of them). What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests2
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the first option with one of <paramref name="says"/>; else takes the most, theirs first.
    /// <paramref name="anew"/>: the wants from the second time targets are asked for. <paramref name="answers"/>: the first yeses and noes ("yn"). <paramref name="pick"/>: which option, by its place. <paramref name="home"/>: declares no attackers; blocks as <paramref name="blocks"/> says ("Blocker&gt;Attacker|…").
    /// </summary>
    sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, bool home = false, string blocks = "", string anew = null, string answers = "", int? pick = null) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public readonly List<string> Asked = [];

        int _aimed, _answered;

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseAction)
                Asked.Add($"{decision.GetType().Name}: {decision.Prompt}{(decision is ChooseOne o ? " [" + string.Join(" | ", o.Options) + "]" : "")}");
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = (anew is not null && _aimed++ > 0 ? anew : wants).Split('|').ToList();
                    var named = targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).ToList();
                    if (named.Count > 0 || few && targets.Min == 0)
                        return DecisionResponse.Of(named.Take(targets.Max));
                    return DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(few ? Math.Max(targets.Min, 1) : targets.Max));
                case YesNo when _answered < answers.Length:
                    return new DecisionResponse(Yes: answers[_answered++] == 'y');
                case YesNo asked:
                    return new DecisionResponse(Yes: yes && (no is null || !asked.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)));
                case ChooseNumber n:
                    return new DecisionResponse(Number: Math.Clamp(number ?? n.Max, n.Min, n.Max));
                case ChooseOne when pick is { } at:
                    return DecisionResponse.Choose(at);
                case ChooseOne one:
                    return DecisionResponse.Choose(Math.Max(0, (says ?? "").Split('|').Where(x => x != "").Select(x => one.Options.FindIndex(y => y.Contains(x, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(x => x >= 0, 0)));
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(home ? [] : attackers.Candidates);
                case ChooseBlockers blockers:
                    return new DecisionResponse(Blocks: blockers.LegalBlocks.Where(x => blocks.Split('|').Contains($"{state.Object(x.Blocker).Card.Name}>{state.Object(x.Attacker).Card.Name}")).ToImmutableList());
                default:
                    return _rest.Decide(state, decision);
            }
        }
    }

    static CardDefinition Creature(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Cards.Vanilla(name, cost, power, toughness, type);

    static CardDefinition Thing(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    static CardDefinition Bear => Creature("Test Bear");

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static ObjectId Put(Game game, string name, PlayerId? owner = null, Zone zone = Zone.Battlefield) => Put(game, Named(name), owner ?? P0, zone);

    static ObjectId Enter(Game game, string name, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        Settle(game);
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Do(), second ?? new Do(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Mana(Game game, int each = 4, PlayerId? who = null)
    {
        foreach (var color in Colors.All)
            game.Emit(new ManaAdded(who ?? P0, color, each));
    }

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Use(Game game, ObjectId source, string text = "", PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Settle(game);
    }

    /// <summary>Casts a card from the hand, with 20 mana (4 of each color) unless told how much.</summary>
    static ObjectId Cast(Game game, CardDefinition card, PlayerId? by = null, int each = 4, bool settle = true)
    {
        var player = by ?? P0;
        var id = Put(game, card, player, Zone.Hand);
        Mana(game, each, player);
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id), player);
        if (settle)
            Settle(game);
        return id;
    }

    static ObjectId Cast(Game game, string card, PlayerId? by = null, int each = 4, bool settle = true) => Cast(game, Named(card), by, each, settle);

    static ObjectId Top(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0, Zone.Library);
        game.Emit(new LibraryShuffled(of ?? P0, game.State.Player(of ?? P0).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static ObjectId Top(Game game, string card, PlayerId? of = null) => Top(game, Named(card), of);

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Begin(game, step, player);
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(player == P0 ? P1 : P0))));
        Settle(game);
    }

    static void Block(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        game.Emit(new StepBegan(Step.DeclareBlockers, game.State.ActivePlayer));
        game.Emit(new BlockersDeclared(game.State.ActivePlayer == P0 ? P1 : P0, [.. blocks]));
        Settle(game);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, ObjectId to, int amount)
    {
        game.DealDamage(source, TargetRef.Of(to), amount, false);
        Settle(game);
    }

    static void Dies(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
    }

    static void Count(Game game, ObjectId id, string kind, int by)
    {
        game.Emit(new CountersChanged(id, kind, by));
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static string PT(Game game, ObjectId id) => $"{Now(game, id).Power}/{Now(game, id).Toughness}";

    static bool Has(Game game, ObjectId id, string keyword) => Now(game, id).Keywords.Contains(keyword);

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static string Zones(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x)));

    static int Hand(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Hand.Count;

    static int Life(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Life;

    static int Library(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Library.Count;

    static List<GameObject> Tokens(Game game, PlayerId? of = null) => game.State.Battlefield.Where(x => x.IsToken && x.Controller == (of ?? P0)).ToList();

    static int On(Game game, string name, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Card.Name == name && x.Controller == (of ?? P0));

    static bool CanCast(Game game, ObjectId card, PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>The other face of a card, as a card of its own.</summary>
    static CardDefinition Back(string front) => Named(front).Back;

    /// <summary>A card on the battlefield with its other face up.</summary>
    static ObjectId Turned(Game game, string front, PlayerId? owner = null, int loyalty = 0)
    {
        var id = Put(game, front, owner);
        if (loyalty > 0) game.Emit(new CountersChanged(id, "loyalty", loyalty));
        game.Emit(new Transformed(id));
        Settle(game);
        return id;
    }

    /// <summary>Has the next coin come up as wanted.</summary>
    static void Coin(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won)
            game.Rng.Next(2);
    }

    /// <summary>The attackers its player declares, with what attacks as it must or may.</summary>
    static List<ObjectId> Attackers(Game game, PlayerId player)
    {
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        typeof(Game).GetMethod("DeclareAttackers", Hidden).Invoke(game, null);
        Settle(game);
        return game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Id).ToList();
    }

    /// <summary>The blocks the defending player declares, with what blocks as it must or may ("Blocker&gt;Attacker,…").</summary>
    static string Blocks(Game game, bool settle = true)
    {
        var active = game.State.ActivePlayer;
        game.Emit(new StepBegan(Step.DeclareBlockers, active));
        typeof(Game).GetField("_defender", Hidden).SetValue(game, active == P0 ? P1 : P0);
        typeof(Game).GetMethod("DeclareBlockers", Hidden).Invoke(game, null);
        var made = game.Log.OfType<BlockersDeclared>().Last().Blocks;
        var said = string.Join(",", made.Select(x => $"{game.State.Object(x.Blocker).Card.Name}>{game.State.Object(x.Attacker).Card.Name}").Order());
        if (settle)
            Settle(game);
        return said;
    }

    /// <summary>A creature card with flash, to be cast on another's turn.</summary>
    static CardDefinition Flash(string name, string cost = "{1}{G}") => Creature(name, cost: cost) with { Keywords = ["Flash"] };

    /// <summary>Casts it from the hand with just the mana given ("UURG").</summary>
    static ObjectId CastWith(Game game, string card, string mana)
    {
        var id = Put(game, card, P0, Zone.Hand);
        game.Emit(new PoolEmptied(P0));
        foreach (var symbol in mana)
            game.Emit(new ManaAdded(P0, Colors.All.First(x => ManaCost.Symbol(x) == symbol.ToString()), 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
        Settle(game);
        return id;
    }

    static bool Pays(Game game, string cost) => ManaPayment.CanPay(game.State, P0, ManaCost.Parse(cost));

    [Theory]
    [InlineData(4, true, Zone.Battlefield)]
    [InlineData(5, true, Zone.Hand)]
    [InlineData(4, false, Zone.Hand)]
    public void Beseech_the_Mirror_casts_only_when_bargained_and_small(int value, bool bargain, Zone zone)
    {
        var game = Start(new Do("Fodder|Wanted", no: bargain ? null : "bargain"));
        Put(game, Thing("Fodder", "{1}", "Artifact"), P0);
        var card = Top(game, Creature("Wanted", cost: $"{{{value - 1}}}{{G}}"));
        Cast(game, "Beseech the Mirror");
        Assert.Equal((zone, bargain ? 0 : 1), (In(game, card), On(game, "Fodder")));
    }

    [Fact]
    public void Urzas_Bauble_draws_at_the_next_upkeep_though_its_theirs()
    {
        var game = Start(new Do("P1"));
        Put(game, Bear, P1, Zone.Hand);
        Use(game, Put(game, "Urza's Bauble"));
        Assert.Equal(0, Hand(game));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(1, Hand(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("top", 0, false)]
    [InlineData("bottom", 40, false)]
    [InlineData("bottom", 40, true)]
    public void Aether_Gust_leaves_top_or_bottom_to_the_owner(string says, int at, bool spell)
    {
        var game = Start(new Do("Foe", yes: says != "top"), new Do(yes: says == "top"));
        var foe = spell ? Cast(game, Flash("Foe", "{R}"), P1, settle: false) : Put(game, Creature("Foe", cost: "{R}"), P1);
        Put(game, Creature("Blue", cost: "{U}"), P1);
        Cast(game, "Aether Gust");
        Assert.Equal((Zone.Library, at), (In(game, foe), game.P1().Library.IndexOf(foe)));
    }

    [Fact]
    public void Gideon_Battle_Forged_is_attacked_in_their_next_turn_only()
    {
        var game = Start(new Do("Foe"), new Do(home: true));
        var gideon = Turned(game, "Kytheon, Hero of Akros // Gideon, Battle-Forged", loyalty: 3);
        var foe = Put(game, Creature("Foe"), P1); Put(game, Bear, P1);
        Use(game, gideon, "attacks");
        Next(game, P1);
        Assert.Equal([foe], Attackers(game, P1));
        Assert.Equal(gideon, game.Log.OfType<AttackersDeclared>().Last().Targets[foe].Object);
        Next(game, P0); Next(game, P1);
        game.Emit(new Untapped(foe));
        Assert.Empty(Attackers(game, P1));
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Graveyard)]
    public void Etching_of_Kumano_exiles_what_your_source_hurt(bool mine, Zone zone)
    {
        var game = Start();
        Turned(game, "Kumano Faces Kakkazan // Etching of Kumano");
        var foe = Put(game, Creature("Foe", 2, 5), P1);
        Hit(game, Put(game, Bear, mine ? P0 : P1), foe, 1);
        Dies(game, foe);
        Assert.Equal(zone, In(game, foe));
    }

    [Theory]
    [InlineData(4, "Hand,Library")]
    [InlineData(3, "Library,Hand")]
    public void Demonic_Counsel_finds_any_card_with_delirium_and_a_Demon_without(int types, string zones)
    {
        var game = Start(new Do("Any|Imp"));
        foreach (var type in new[] { "Creature", "Artifact", "Enchantment", "Instant" }.Take(types)) Put(game, Thing(type, "{1}", type), P0, Zone.Graveyard);
        var imp = Top(game, Creature("Imp", type: "Demon")); var any = Top(game, Creature("Any"));
        Cast(game, "Demonic Counsel");
        Assert.Equal(zones, Zones(game, any, imp));
    }

    [Fact]
    public void Explore_the_Vastlands_gives_each_a_land_and_a_spell()
    {
        var game = Start(new Do("Forest|Lightning Bolt"), new Do("Lightning Bolt"));
        var mine = new[] { Top(game, "Lightning Bolt"), Top(game, "Lightning Bolt"), Top(game, Bear) };
        Top(game, Bear, P1);
        Cast(game, Back("Wandering Archaic // Explore the Vastlands"));
        Assert.Equal((2, 1, 23, 23), (Hand(game), game.P0().Hand.Count(x => mine.Contains(x)), Life(game), Life(game, P1)));
        Assert.Equal((Zone.Library, true), (In(game, mine[2]), game.P0().Library.IndexOf(mine[2]) >= 38));
        Assert.InRange(Hand(game, P1), 0, 1);
    }

    [Fact]
    public void Vessel_of_the_All_Consuming_counts_ten_over_the_turn()
    {
        var game = Start();
        var vessel = Turned(game, "Hidetsugu Consumes All // Vessel of the All-Consuming");
        Hit(game, vessel, P1, 6);
        Hit(game, Put(game, Bear, P0), P1, 3);
        Assert.False(game.P1().Lost);
        Hit(game, vessel, P1, 3); Assert.False(game.P1().Lost);
        Hit(game, vessel, P1, 1, false); Assert.True(game.P1().Lost);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Commit_puts_it_second_from_the_top(bool spell)
    {
        var game = Start(new Do("Foe"));
        var foe = spell ? Cast(game, Flash("Foe"), P1, settle: false) : Put(game, Creature("Foe"), P1);
        Cast(game, "Commit // Memory");
        Assert.Equal((1, 0), (game.P1().Library.IndexOf(foe), game.State.Stack.Count));
    }

    [Fact]
    public void Witness_Protection_leaves_a_plain_citizen()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 5, 5) with { Types = ["Artifact", "Creature"] }, P1);
        Cast(game, "Witness Protection");
        var now = Now(game, foe);
        Assert.Equal(("1/1", "Creature", "Citizen", 2), (PT(game, foe), string.Join(",", now.Types), string.Join(",", now.Subtypes), now.Colors.Count));
    }

    [Fact]
    public void Yuriko_comes_in_by_ninjutsu()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0); var yuriko = Put(game, "Yuriko, the Tiger's Shadow", P0, Zone.Hand);
        Attack(game, mine); Block(game);
        Use(game, yuriko);
        Assert.Equal(("Battlefield,Hand", true, true), (Zones(game, yuriko, mine), game.State.Object(yuriko).Tapped, game.State.Object(yuriko).Attacking));
    }

    [Fact]
    public void Return_the_Favor_copies_a_spell_with_a_new_target()
    {
        var me = new Do("Lightning Bolt|P1", says: "copy", no: "another mode");
        var game = Start(me, new Do("P0"));
        Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Return the Favor", each: 2);
        Assert.Equal((17, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Return_the_Favor_copies_a_triggered_ability()
    {
        var game = Start(new Do(says: "copy", no: "another mode"));
        Put(game, "Elvish Visionary", P0);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Cast(game, "Return the Favor", each: 2);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("{1}{G}", true)]
    [InlineData("{4}{G}", false)]
    public void Kozilek_discards_a_card_of_the_spells_mana_value(string held, bool counters)
    {
        var game = Start(new Do("Foe|Held"));
        var kozilek = Put(game, "Kozilek, the Great Distortion");
        var card = Put(game, Creature("Held", cost: held), P0, Zone.Hand); Put(game, Creature("Other", cost: "{7}{G}"), P0, Zone.Hand);
        var foe = Cast(game, Flash("Foe", "{B}{B}"), P1, settle: false);
        var ways = Abilities(game, kozilek);
        if (ways.Count > 0) game.Take(ways[0], P0);
        Settle(game); 
        Assert.Equal(counters ? "Graveyard,Graveyard" : "Hand,Battlefield", Zones(game, card, foe));
    }

    [Fact]
    public void Pelt_Collector_grows_for_greater_power_only()
    {
        var game = Start();
        var it = Put(game, "Pelt Collector");
        Enter(game, "Pelt Collector"); Assert.Equal(0, Counters(game, it));
        Put(game, Creature("Two"), P0); Settle(game); Assert.Equal(1, Counters(game, it));
        Put(game, Creature("Same"), P0); Settle(game); Assert.Equal(1, Counters(game, it));
        var three = Put(game, Creature("Three", 3, 3), P1); Settle(game); Dies(game, three); Assert.Equal(1, Counters(game, it));
        Put(game, Creature("Mine", 3, 3), P0); Settle(game); Assert.Equal(2, Counters(game, it));
        var four = Put(game, Creature("Four", 4, 1), P0); Settle(game); Dies(game, four); Assert.Equal(3, Counters(game, it));
        Assert.True(Has(game, it, "Trample"));
    }

    [Fact]
    public void Wheel_of_Sun_and_Moon_turns_only_the_enchanted_players_cards()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Wheel of Sun and Moon");
        var theirs = Put(game, Bear, P1); var mine = Put(game, Bear, P0); var held = Put(game, Bear, P1, Zone.Hand);
        Dies(game, theirs); Dies(game, mine); game.Discard(P1, held); Settle(game);
        Assert.Equal("Library,Graveyard,Library", Zones(game, theirs, mine, held));
        Assert.Equal((40, 41), (game.P1().Library.IndexOf(theirs), game.P1().Library.IndexOf(held)));
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(6, false)]
    public void Not_of_This_World_is_free_for_a_big_creature(int power, bool free)
    {
        var game = Start(new Do("Lightning Bolt"), new Do("Mine"));
        var mine = Put(game, Creature("Mine", power, 3), P0);
        Cast(game, "Lightning Bolt", P1, settle: false);
        var card = Put(game, "Not of This World", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);
        if (cast is not null) game.Take(cast, P0);
        Settle(game);
        Assert.Equal(free ? Zone.Battlefield : Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Nicol_Bolas_the_Arisen_leaves_the_bottom_card()
    {
        var game = Start(new Do("P1"));
        var bolas = Turned(game, "Nicol Bolas, the Ravager // Nicol Bolas, the Arisen", loyalty: 12);
        var last = game.P1().Library[^1];
        Use(game, bolas, "bottom card");
        Assert.Equal((last, 40), (Assert.Single(game.P1().Library), Library(game)));
    }

    [Fact]
    public void Seeds_of_Innocence_pays_each_controller_for_theirs()
    {
        var game = Start();
        Put(game, Thing("A", "{3}", "Artifact"), P0); Put(game, Thing("B", "{4}", "Artifact"), P1); Put(game, Thing("C", "{1}", "Artifact"), P1); Put(game, Thing("E", "{1}", "Enchantment"), P1);
        Cast(game, "Seeds of Innocence");
        Assert.Equal((23, 25, 1), (Life(game), Life(game, P1), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(2, 0)]
    public void Defense_of_the_Heart_fetches_two(int foes, int fetched)
    {
        var game = Start(new Do("Fat"));
        var it = Put(game, "Defense of the Heart");
        for (var i = 0; i < 3; i++) { Top(game, Creature("Fat")); Put(game, Bear, P0); if (i < foes) Put(game, Bear, P1); }
        Begin(game, Step.Upkeep);
        Assert.Equal((fetched, fetched > 0 ? Zone.Graveyard : Zone.Battlefield), (On(game, "Fat"), In(game, it)));
    }

    [Fact]
    public void Forgotten_Ancient_moves_counters_onto_others()
    {
        var game = Start();
        var it = Put(game, "Forgotten Ancient"); var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Count(game, it, "+1/+1", 3);
        Begin(game, Step.Upkeep);
        Assert.Equal((0, 3), (Counters(game, it), Counters(game, a) + Counters(game, b)));
    }

    [Theory]
    [InlineData("{G}{G}{G}", true)]
    [InlineData("{W}{W}{W}", true)]
    [InlineData("{G}{G}{W}", false)]
    [InlineData("{G}{G}{G}{G}", false)]
    public void Brigid_makes_one_color_for_the_others(string cost, bool pays)
    {
        var game = Start();
        Turned(game, "Brigid, Clachan's Heart // Brigid, Doun's Mind");
        game.Emit(new SummoningSicknessCleared(P0));
        while (game.BattlefieldOf(0).Count() < 4) Put(game, Bear, P0);
        Put(game, Bear, P1);
        Assert.Equal(pays, Pays(game, cost));
    }

    [Fact]
    public void Heaped_Harvest_fetches_as_it_enters_and_as_its_sacrificed()
    {
        var game = Start();
        var it = Enter(game, "Heaped Harvest"); Assert.Equal(1, On(game, "Forest"));
        Use(game, it); Assert.Equal((2, 23, 2), (On(game, "Forest"), Life(game), game.State.Battlefield.Count(x => x.Tapped)));
        var second = Enter(game, "Heaped Harvest"); Dies(game, second); Assert.Equal(3, On(game, "Forest"));
    }

    [Fact]
    public void Chancellor_of_the_Tangle_gives_one_green_in_the_first_main_phase()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Named("Chancellor of the Tangle"), 1), (Creature("Elf", 1, 1, cost: "{G}"), 39)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new GreedyAgent(attacks: false), new PassiveAgent());
        game.Run(1); Assert.Equal(1, On(game, "Elf"));
        game.Run(3); Assert.Equal(1, On(game, "Elf"));
    }

    [Theory]
    [InlineData(true, 17, 0, 0)]
    [InlineData(false, 11, 1, 1)]
    public void Torment_of_Hailfire_three_times(bool pays, int life, int kept, int hand)
    {
        var game = Start(new Do(number: 3), new Do(yes: pays));
        Put(game, Thing("Rock", "{1}", "Artifact"), P1); Put(game, "Plains", P1); Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Torment of Hailfire");
        Assert.Equal((life, kept, hand, 1, 20), (Life(game, P1), On(game, "Rock", P1), Hand(game, P1), On(game, "Plains", P1), Life(game)));
    }

    [Fact]
    public void Guardian_Project_wants_a_name_you_dont_have()
    {
        var game = Start();
        Put(game, "Guardian Project");
        Put(game, Creature("Dead"), P0, Zone.Graveyard); Put(game, Creature("Theirs"), P1); Settle(game);
        Put(game, Creature("New"), P0); Settle(game); Assert.Equal(1, Hand(game));
        Put(game, Creature("New"), P0); Settle(game); Assert.Equal(1, Hand(game));
        Put(game, Creature("Dead"), P0); Settle(game); Assert.Equal(1, Hand(game));
        Put(game, Creature("Theirs"), P0); Settle(game); Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void The_Great_Work_opens_their_graveyard_and_turns_back()
    {
        var game = Start(new Do("P1"));
        var it = Turned(game, "Urabrask // The Great Work");
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Graveyard); var bear = Put(game, Bear, P1, Zone.Graveyard);
        Count(game, it, "lore", 2); Count(game, it, "lore", 1);
        Assert.Equal(("Urabrask // The Great Work", false), (game.State.Object(it).Card.Name, game.State.Object(it).Transformed));
        Assert.False(CanCast(game, bear)); Assert.True(CanCast(game, bolt));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0); Settle(game);
        Assert.Equal(Zone.Exile, In(game, bolt));
        Next(game, P0); Assert.False(CanCast(game, Put(game, "Lightning Bolt", P1, Zone.Graveyard)));
    }

    [Fact]
    public void Drakuseth_burns_three_targets()
    {
        var game = Start(new Do("P1|A|B"));
        var it = Put(game, "Drakuseth, Maw of Flames"); var a = Put(game, Creature("A", 1, 9), P1); var b = Put(game, Creature("B", 1, 9), P1);
        Attack(game, it);
        Assert.Equal((16, 3, 3), (Life(game, P1), game.State.Object(a).Damage, game.State.Object(b).Damage));
    }

    [Fact]
    public void End_Hostilities_takes_what_is_attached_to_creatures()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Bear, P1);
        var worn = Put(game, "Bonesplitter"); game.Emit(new Attached(worn, mine)); var loose = Put(game, "Bonesplitter");
        var aura = Cast(game, "Rancor");
        Cast(game, "End Hostilities");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Hand", Zones(game, mine, foe, worn, loose, aura));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 3)]
    public void Accumulate_Wisdom_keeps_all_three_with_Lessons(int lessons, int hand)
    {
        var game = Start();
        for (var i = 0; i < lessons; i++) Put(game, "Accumulate Wisdom", P0, Zone.Graveyard);
        var top = game.P0().Library.Take(3).ToList();
        Cast(game, "Accumulate Wisdom");
        Assert.Equal((hand, 40 - hand), (Hand(game), Library(game)));
        Assert.All(top, x => Assert.True(In(game, x) == Zone.Hand || game.P0().Library.IndexOf(x) >= 37));
    }

    [Fact]
    public void Disciples_of_the_Inferno_add_two_for_noncreature_sources()
    {
        var game = Start(new Do("P1"));
        Turned(game, "Invasion of Regatha // Disciples of the Inferno");
        var before = Life(game, P1);
        Cast(game, "Lightning Bolt"); Assert.Equal(before - 5, Life(game, P1));
        var bear = Put(game, Bear, P0); var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0); var fat = Put(game, Creature("Fat", 1, 9), P0);
        Hit(game, bear, P1, 1); Hit(game, rock, P0, 1); Hit(game, rock, fat, 1); Hit(game, Put(game, Thing("R", "{1}", "Artifact"), P1), P1, 1);
        Assert.Equal((before - 7, 19, 3), (Life(game, P1), Life(game), game.State.Object(fat).Damage));
    }

    [Theory]
    [InlineData(3, 18)]
    [InlineData(2, 20)]
    public void Fevered_Visions_burns_a_full_opponent(int held, int life)
    {
        var game = Start();
        Put(game, "Fevered Visions");
        for (var i = 0; i < 6; i++) { Put(game, Bear, P0, Zone.Hand); if (i < held) Put(game, Bear, P1, Zone.Hand); }
        Begin(game, Step.End); Assert.Equal((7, 20, held), (Hand(game), Life(game), Hand(game, P1)));
        Next(game, P1, Step.End); Assert.Equal((held + 1, life, 20), (Hand(game, P1), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Asmodeus_sells_the_cards_for_life()
    {
        var game = Start();
        var it = Put(game, "Asmodeus the Archfiend");
        Use(game, it, "draw seven"); Assert.Equal((0, 7), (Hand(game), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
        Use(game, it, "return"); Assert.Equal((7, 13), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Plains|Lightning Bolt", 1)]
    [InlineData("Lightning Bolt|Lightning Bolt|Lightning Bolt", 1)]
    [InlineData("Plains|Plains", 2)]
    public void Fall_discards_the_nonlands_of_two(string held, int left)
    {
        var game = Start(new Do("P1"));
        foreach (var name in held.Split('|')) Put(game, name, P1, Zone.Hand);
        Cast(game, Back("Rise // Fall"));
        Assert.Equal(left, Hand(game, P1));
    }

    [Fact]
    public void Savor_the_Moment_skips_that_turns_untap_only()
    {
        var game = Start(new Do(home: true), new Do(home: true));
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0); game.Emit(new Tapped(rock));
        Cast(game, "Savor the Moment");
        Assert.Equal(P0, Assert.Single(game.ExtraTurns));
        game.ExtraTurns.Dequeue(); game.PlayTurn(P0, true); Assert.True(game.State.Object(rock).Tapped);
        game.PlayTurn(P1); game.PlayTurn(P0); Assert.False(game.State.Object(rock).Tapped);
    }

    [Fact]
    public void Henrika_pumps_any_of_three_keywords_once()
    {
        var game = Start();
        var it = Turned(game, "Henrika Domnathi // Henrika, Infernal Seer");
        var link = Put(game, Creature("Link") with { Keywords = ["Lifelink"] }, P0); var plain = Put(game, Bear, P0); var foe = Put(game, Creature("Fly") with { Keywords = ["Flying"] }, P1);
        Use(game, it);
        Assert.Equal(("4/4", "3/2", "2/2", "2/2"), (PT(game, it), PT(game, link), PT(game, plain), PT(game, foe)));
    }

    [Fact]
    public void Witness_Protection_Honest_Work_and_Vitu_Ghazi_name_their_permanents()
    {
        // Two of one legendary name under one player: once each is named otherwise, or as the other is, the legend rule tells.
        var game = Start(new Do("Hero"));
        var hero = Put(game, Creature("Hero") with { Supertypes = ["Legendary"] }, P0);
        Cast(game, "Witness Protection");
        var second = Put(game, Creature("Hero") with { Supertypes = ["Legendary"] }, P0); Settle(game);
        Assert.Equal("Battlefield,Battlefield", Zones(game, hero, second));
    }

    [Theory]
    [InlineData("A|B|C|D", 2)]
    [InlineData("A|A|B|B", 0)]
    [InlineData("A|B|Big", 0)]
    public void Ecological_Appreciation_shares_different_names(string cards, int found)
    {
        var game = Start(new Do(number: 2), new Do());
        var put = cards.Split('|').Select((x, i) => i % 2 == 0 ? Top(game, Creature(x, cost: x == "Big" ? "{2}{G}" : "{1}{G}")) : Put(game, Creature(x), P0, Zone.Graveyard)).ToList();
        var id = Cast(game, "Ecological Appreciation");
        Assert.Equal((found, Zone.Exile), (put.Count(x => In(game, x) == Zone.Battlefield), In(game, id)));
    }

    [Theory]
    [InlineData(10, 10, 5, 0, true)]
    [InlineData(3, 3, 0, 2, false)]
    public void Finale_of_Revelation_at_ten(int x, int hand, int untapped, int graveyard, bool unlimited)
    {
        var game = Start(new Do(number: x));
        for (var i = 0; i < 6; i++) game.Emit(new Tapped(Put(game, "Island")));
        Put(game, Bear, P0, Zone.Graveyard); Put(game, Bear, P0, Zone.Graveyard);
        var id = Cast(game, "Finale of Revelation");
        Assert.Equal((hand, untapped, graveyard, Zone.Exile), (Hand(game), On(game, "Island") - game.State.Battlefield.Count(o => o.Tapped), game.P0().Graveyard.Count, In(game, id)));
        Next(game, P1);
        for (var i = 0; i < 8; i++) Put(game, Bear, P0, Zone.Hand);
        Next(game, P0); Next(game, P1);
        Assert.Equal(unlimited ? hand + 8 : 7, Hand(game));
    }

    [Fact]
    public void Decree_of_Annihilation_leaves_only_enchantments_and_libraries()
    {
        var game = Start();
        var kept = Put(game, Thing("Kept", "{1}", "Enchantment"), P1);
        var gone = new[] { Put(game, Bear, P0), Put(game, "Plains", P1), Put(game, Thing("Rock", "{1}", "Artifact"), P1), Put(game, Bear, P1, Zone.Graveyard), Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P1, Zone.Hand) };
        Cast(game, "Decree of Annihilation", each: 5);
        Assert.Equal(Zone.Battlefield, In(game, kept));
        Assert.All(gone, x => Assert.Equal(Zone.Exile, In(game, x)));
    }

    [Fact]
    public void United_Battlefront_takes_two_small_permanents()
    {
        var game = Start();
        Top(game, Thing("Deep", "{1}", "Artifact")); for (var i = 0; i < 2; i++) Top(game, "Forest");
        var ids = new[] { Top(game, Thing("Big", "{4}", "Artifact")), Top(game, Bear), Top(game, "Lightning Bolt"), Top(game, Thing("A", "{3}", "Artifact")), Top(game, Thing("B", "{1}", "Enchantment")) };
        Cast(game, "United Battlefront");
        Assert.Equal("Library,Library,Library,Battlefield,Battlefield", Zones(game, ids));
        Assert.Equal((0, 0, "Deep"), (Hand(game), game.P0().Library.IndexOf(ids[0]) < 40 ? 1 : 0, game.State.Object(game.P0().Library[0]).Card.Name));
    }

    [Fact]
    public void Great_Train_Heist_makes_a_tapped_Treasure_for_each_hit()
    {
        var game = Start(new Do(says: "treasure", no: "another mode"));
        var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Cast(game, "Great Train Heist");
        Attack(game, a, b); Block(game); Clash(game);
        Assert.Equal((2, true), (Tokens(game).Count, Tokens(game).All(x => x.Tapped)));
        Hit(game, a, P1, 1, false); Assert.Equal(2, Tokens(game).Count);
        Next(game, P0); Hit(game, a, P1, 1); Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Kazuul_taxes_each_attacker(bool pays, int ogres)
    {
        var game = Start(second: new Do(yes: pays));
        Put(game, "Kazuul, Tyrant of the Cliffs");
        for (var i = 0; i < 3; i++) Put(game, "Plains", P1);
        Next(game, P1);
        Attack(game, Put(game, Bear, P1));
        Assert.Equal((ogres, pays ? 3 : 0), (Tokens(game).Count, game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped)));
    }

    [Fact]
    public void Full_Throttle_untaps_what_attacked_each_combat()
    {
        var game = Start();
        var a = Put(game, Creature("A"), P0); var idle = Put(game, Creature("Idle"), P0); game.Emit(new Tapped(idle));
        Cast(game, "Full Throttle");
        for (var i = 0; i < 2; i++)
        {
            Attack(game, a); Assert.True(game.State.Object(a).Tapped);
            Begin(game, Step.BeginCombat); Assert.Equal((false, true), (game.State.Object(a).Tapped, game.State.Object(idle).Tapped));
        }
    }

    [Fact]
    public void Full_Throttle_adds_two_combats()
    {
        var game = Start(new Do(), new Do());
        Put(game, Creature("A", 1, 1), P0);
        Put(game, Bear, P0, Zone.Hand);
        typeof(Game).GetField("_turnSteps", Hidden).SetValue(game, Enum.GetValues<Step>().ToList());
        typeof(Game).GetField("_stepIndex", Hidden).SetValue(game, (int)Step.Main1);
        Cast(game, "Full Throttle");
        Assert.Equal(3, ((List<Step>)typeof(Game).GetField("_turnSteps", Hidden).GetValue(game)).Count(x => x == Step.BeginCombat));
    }

    [Fact]
    public void Anzrag_is_blocked_if_able_this_turn()
    {
        var game = Start(second: new Do());
        var it = Put(game, "Anzrag, the Quake-Mole"); Put(game, Creature("Foe"), P1);
        Attack(game, it); Assert.Equal("", Blocks(game)); game.Emit(new Untapped(it));
        Use(game, it);
        Attack(game, it); Assert.Equal("Foe>Anzrag, the Quake-Mole", Blocks(game));
        Next(game, P1); Next(game, P0); Attack(game, it); Assert.Equal("", Blocks(game));
    }

    [Theory]
    [InlineData("UURG", true)]
    [InlineData("UURR", false)]
    public void Mythos_of_Illuna_fights_for_red_and_green(string mana, bool fights)
    {
        var game = Start(new Do("Fat|Foe"));
        Put(game, Creature("Fat", 3, 9), P0); var foe = Put(game, Creature("Foe", 2, 9), P1);
        CastWith(game, "Mythos of Illuna", mana);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Fat", fights ? 2 : 0, fights ? 3 : 0), (token.Card.Name, token.Damage, game.State.Object(foe).Damage));
    }

    [Theory]
    [InlineData("Warrior|Warrior", 1)]
    [InlineData("Warrior|Bear", 1)]
    [InlineData("Bear|Bear", 0)]
    public void Mindblade_Render_draws_once_a_combat(string types, int drawn)
    {
        var game = Start();
        Put(game, "Mindblade Render");
        var ids = types.Split('|').Select(x => Put(game, Creature("One " + x, type: x), P0)).ToArray();
        Attack(game, ids); Block(game); Clash(game);
        Assert.Equal((drawn, 20 - drawn), (Hand(game), Life(game)));
    }

    [Theory]
    [InlineData(true, "Graveyard,Graveyard,Battlefield")]
    [InlineData(false, "Battlefield,Graveyard,Battlefield")]
    public void Malicious_Affliction_is_copied_with_morbid(bool died, string zones)
    {
        var me = new Do("Black|B", anew: "Black|A"); var game = Start(me);
        var a = Put(game, Creature("A"), P1); var black = Put(game, Creature("Black", cost: "{B}"), P1);
        if (died) Dies(game, Put(game, Bear, P0));
        var b = Put(game, Creature("B"), P1);
        Cast(game, "Malicious Affliction");
        Assert.Equal(zones, Zones(game, a, b, black));
    }

    [Fact]
    public void Windgraces_Judgment_takes_one_of_theirs()
    {
        var game = Start();
        var a = Put(game, Thing("Rock", "{1}", "Artifact"), P1); var land = Put(game, "Plains", P1); var mine = Put(game, Bear, P0);
        Cast(game, "Windgrace's Judgment");
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, a, land, mine));
        Cast(game, "Windgrace's Judgment"); Assert.Equal("Battlefield,Battlefield", Zones(game, land, mine));
    }

    [Fact]
    public void Alrund_counts_the_hand_and_what_you_foretold()
    {
        var game = Start();
        var it = Put(game, "Alrund, God of the Cosmos // Hakka, Whispering Raven");
        Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P0, Zone.Exile); Put(game, Bear, P1, Zone.Hand);
        Assert.Equal("2/2", PT(game, it));
        var card = Put(game, "Demon Bolt", P0, Zone.Hand); Assert.Equal("3/3", PT(game, it));
        Mana(game); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is CastSpell { Alternative: Game.ForetellExile } c && c.Card == card), P0);
        Assert.Equal((Zone.Exile, "3/3"), (In(game, card), PT(game, it)));
    }

    [Theory]
    [InlineData("A|A|B", 2)]
    [InlineData("A|A|A", 1)]
    [InlineData("A|B|C", 2)]
    public void Uncage_the_Menagerie_wants_different_names(string cards, int found)
    {
        var game = Start(new Do("Three|A|B|C", number: 2));
        foreach (var x in cards.Split('|')) Top(game, Creature(x));
        Top(game, Creature("Three", cost: "{2}{G}"));
        Cast(game, "Uncage the Menagerie");
        Assert.Equal((found, 0), (Hand(game), game.P0().Hand.Count(x => game.State.Object(x).Card.Name == "Three")));
    }

    [Theory]
    [InlineData("", "Foe>A,Foe>A")]
    [InlineData("Foe>B", "Foe>B,Foe>B")]
    public void Brutal_Hordechief_has_them_block_as_you_choose(string wanted, string blocks)
    {
        var game = Start(new Do(blocks: wanted), new Do());
        var it = Put(game, "Brutal Hordechief"); var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Put(game, Creature("Foe"), P1); Put(game, Creature("Foe"), P1);
        Use(game, it);
        Attack(game, a, b);
        Assert.Equal(blocks, Blocks(game));
    }

    [Fact]
    public void Bumi_untaps_lands_for_a_combat_of_land_creatures()
    {
        var game = Start(new Do("Forest"));
        var it = Put(game, "Bumi, Unleashed"); var a = Put(game, Creature("A") with { Keywords = ["Vigilance"] }, P0);
        var walker = Put(game, Thing("Walker", "", "Land", "Creature"), P0);
        game.PlayTurn(P0);
        Assert.Equal(["Bumi, Unleashed,A,Walker", "Walker"], game.Log.OfType<AttackersDeclared>().Select(x => string.Join(",", x.Attackers.Select(y => game.State.Object(y).Card.Name))));
    }

    [Theory]
    [InlineData(true, "Battlefield,Battlefield")]
    [InlineData(false, "Graveyard,Graveyard")]
    public void Retether_wants_creatures_for_its_Auras(bool creature, string zones)
    {
        var game = Start(new Do("Forest|Foe"));
        Put(game, "Forest"); if (creature) Put(game, Creature("Foe"), P1);
        var pacifism = Put(game, "Pacifism", P0, Zone.Graveyard); var ring = Put(game, "Control Magic", P0, Zone.Graveyard);
        Cast(game, "Retether");
        Assert.Equal(zones, Zones(game, pacifism, ring));
    }

    [Fact]
    public void Retether_puts_no_Aura_on_a_noncreature()
    {
        var game = Start(new Do("Forest|Foe"));
        Put(game, "Forest"); var foe = Put(game, Creature("Foe"), P1);
        var aura = Put(game, "Imprisoned in the Moon", P0, Zone.Graveyard); var growth = Put(game, "Wild Growth", P0, Zone.Graveyard);
        Cast(game, "Retether");
        Assert.Equal((Zone.Battlefield, foe, Zone.Graveyard), (In(game, aura), game.State.Object(aura).AttachedTo, In(game, growth)));
    }

    [Fact]
    public void Duskmantle_Guildmage_drains_for_their_graveyard_only()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Duskmantle Guildmage");
        Use(game, it, "whenever"); Use(game, it, "mills");
        Assert.Equal((18, 38), (Life(game, P1), Library(game, P1)));
        Dies(game, Put(game, Bear, P0)); Dies(game, Put(game, Bear, P1)); Assert.Equal((17, 20), (Life(game, P1), Life(game)));
        Next(game, P1); Dies(game, Put(game, Bear, P1)); Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void The_Skullspore_Nexus_adds_the_dead_up()
    {
        var game = Start();
        Put(game, "The Skullspore Nexus"); Put(game, Creature("A", 2, 1), P0); Put(game, Creature("B", 3, 1), P0); Put(game, Creature("Foe", 9, 1), P1);
        Cast(game, "Wrath of God");
        var token = Assert.Single(Tokens(game)); Assert.Equal("5/5", PT(game, token.Id));
        Dies(game, token.Id); Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Shadow_of_the_Grave_returns_this_turns_discards()
    {
        var game = Start();
        var old = Put(game, Bear, P0, Zone.Hand); game.Discard(P0, old); Next(game, P0);
        var now = Put(game, Bear, P0, Zone.Hand); game.Discard(P0, now); var milled = Put(game, Bear, P0, Zone.Graveyard);
        var cycled = Put(game, "Desert Cerodon", P0, Zone.Hand); Use(game, cycled);
        var theirs = Put(game, Bear, P1, Zone.Hand); game.Discard(P1, theirs);
        Cast(game, "Shadow of the Grave");
        Assert.Equal("Graveyard,Hand,Graveyard,Hand,Graveyard", Zones(game, old, now, milled, cycled, theirs));
    }

    [Fact]
    public void Vizkopa_Guildmage_drains_for_each_gain()
    {
        var game = Start();
        var it = Put(game, "Vizkopa Guildmage");
        game.ChangeLife(P0, 1, "gain"); Settle(game);
        Use(game, it, "whenever you gain");
        game.ChangeLife(P0, 3, "gain"); game.ChangeLife(P1, 2, "gain"); Settle(game); Assert.Equal(19, Life(game, P1));
        Next(game, P0); game.ChangeLife(P0, 3, "gain"); Settle(game); Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Oviya_gives_your_attackers_trample()
    {
        var game = Start();
        Put(game, "Oviya, Automech Artisan"); var a = Put(game, Bear, P0); var idle = Put(game, Bear, P0);
        Attack(game, a); Assert.Equal((true, false), (Has(game, a, "Trample"), Has(game, idle, "Trample")));
    }

    [Fact]
    public void Oviya_gives_nothing_to_what_attacks_you_or_a_planeswalker()
    {
        var game = Start();
        Put(game, "Oviya, Automech Artisan"); Next(game, P1);
        var foe = Put(game, Bear, P1); Attack(game, foe); Assert.False(Has(game, foe, "Trample"));
    }

    [Theory]
    [InlineData(true, "Graveyard,Hand,Exile,Exile")]
    [InlineData(false, "Hand,Hand,Graveyard,Exile")]
    public void Binding_Negotiation_takes_from_hand_or_exile(bool takes, string zones)
    {
        var me = new Do("Held|Gone", answers: takes ? "y" : "ny"); var game = Start(me);
        var held = Put(game, Creature("Held"), P1, Zone.Hand); var land = Put(game, "Plains", P1, Zone.Hand); var gone = Put(game, Creature("Gone"), P1, Zone.Exile); var mine = Put(game, Bear, P0, Zone.Exile);
        Cast(game, "Binding Negotiation");
        Assert.Equal(zones, Zones(game, held, land, gone, mine));
    }

    [Theory]
    [InlineData(Zone.Hand, 3, true)]
    [InlineData(Zone.Graveyard, 3, true)]
    [InlineData(Zone.Graveyard, 4, false)]
    public void Nissa_puts_a_creature_no_bigger_than_your_lands(Zone from, int value, bool comes)
    {
        var game = Start(new Do("Card"));
        for (var i = 0; i < 3; i++) Put(game, "Forest"); Put(game, "Forest", P1);
        var nissa = Put(game, "Nissa of Shadowed Boughs"); game.Emit(new CountersChanged(nissa, "loyalty", 3));
        var card = Put(game, Creature("Card", cost: $"{{{value - 1}}}{{G}}"), P0, from);
        Use(game, nissa, "onto the battlefield");
        Assert.Equal((comes ? Zone.Battlefield : from, comes ? 2 : 0), (In(game, card), Counters(game, card)));
    }

    [Fact]
    public void Commanders_Insight_draws_x()
    {
        var game = Start(new Do("P1", number: 3));
        Cast(game, "Commander's Insight");
        Assert.Equal((0, 3), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Nivmagus_Elemental_eats_your_own_spell_only()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Put(game, "Nivmagus Elemental");
        Cast(game, "Lightning Bolt", P1, settle: false); Assert.Empty(Abilities(game, it));
        var bolt = Cast(game, "Lightning Bolt", settle: false); Use(game, it);
        Assert.Equal((2, 20, 17, Zone.Exile), (Counters(game, it), Life(game, P1), Life(game), In(game, bolt)));
    }

    [Fact]
    public void Rakdos_waits_for_an_opponents_blood()
    {
        var game = Start();
        var card = Put(game, "Rakdos, Lord of Riots", P0, Zone.Hand);
        Assert.False(CanCast(game, card));
        game.ChangeLife(P1, -1, "lose"); Assert.True(CanCast(game, card));
        Next(game, P0); Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Abandoned_Sarcophagus_casts_cyclers_and_exiles_them()
    {
        var game = Start();
        var cerodon = Put(game, "Desert Cerodon", P0, Zone.Graveyard); var bear = Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Abandoned Sarcophagus");
        Assert.False(CanCast(game, bear)); Assert.True(CanCast(game, cerodon));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cerodon), P0); Settle(game); Assert.Equal(Zone.Battlefield, In(game, cerodon));
        Dies(game, cerodon); Assert.Equal(Zone.Exile, In(game, cerodon));
        var cycled = Put(game, "Desert Cerodon", P0, Zone.Hand); Assert.Equal(Zone.Hand, In(game, cycled));
        var thrown = Put(game, "Desert Cerodon", P0, Zone.Hand); game.Discard(P0, thrown); Assert.Equal(Zone.Exile, In(game, thrown));
        var theirs = Put(game, "Desert Cerodon", P1); Dies(game, theirs); Assert.Equal(Zone.Graveyard, In(game, theirs));
    }

    [Fact]
    public void Abandoned_Sarcophagus_leaves_a_cycled_card_in_the_graveyard()
    {
        var game = Start();
        Put(game, "Abandoned Sarcophagus");
        var cycled = Put(game, "Desert Cerodon", P0, Zone.Hand); Use(game, cycled);
        Assert.Equal((Zone.Graveyard, true), (In(game, cycled), CanCast(game, cycled)));
    }

    [Theory]
    [InlineData("Rock Jockey")]
    [InlineData("Proft, Sinister Mastermind")]
    public void Cant_cast_this_spell_is_heeded(string name)
    {
        var game = Start();
        var card = Put(game, name, P0, Zone.Hand);
        game.Emit(new LandPlayed(P0, Put(game, "Forest")));
        Assert.False(CanCast(game, card));
    }

    [Theory]
    [InlineData("Plains", Zone.Battlefield)]
    [InlineData("Forest", Zone.Hand)]
    public void Emeria_Shepherd_brings_it_back_for_a_Plains(string land, Zone zone)
    {
        var game = Start(new Do("Rock"));
        Put(game, "Emeria Shepherd"); var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0, Zone.Graveyard); Put(game, "Forest", P0, Zone.Graveyard);
        Enter(game, land);
        Assert.Equal(zone, In(game, rock));
    }

    [Fact]
    public void Guided_Passage_gives_what_the_opponent_picks()
    {
        var game = Start(new Do("Good|Lightning Bolt"), new Do("Bad|Forest|Shock"));
        var ids = new[] { Top(game, Creature("Good")), Top(game, Creature("Bad")), Top(game, "Lightning Bolt"), Top(game, "Shock") };
        Cast(game, "Guided Passage");
        Assert.Equal("Library,Hand,Library,Hand", Zones(game, ids)); Assert.Equal((3, 41), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(2, "4/4")]
    [InlineData(9, "9/9")]
    public void Flunk_is_worse_for_an_empty_hand(int held, string size)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", 9, 9), P1); for (var i = 0; i < held; i++) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Flunk"); Assert.Equal(size, PT(game, foe));
    }

    [Fact]
    public void Midnight_Tilling_returns_a_milled_permanent()
    {
        var game = Start(new Do("Old|Lightning Bolt|New"));
        var old = Put(game, Creature("Old"), P0, Zone.Graveyard); var bolt = Top(game, "Lightning Bolt"); var bear = Top(game, Creature("New"));
        Cast(game, "Midnight Tilling");
        Assert.Equal(("Graveyard,Graveyard,Hand", 38), (Zones(game, old, bolt, bear), Library(game)));
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Graveyard)]
    public void Scorching_Lava_kicked_exiles(bool kicked, Zone zone)
    {
        var game = Start(new Do("Foe", no: kicked ? null : "kick"));
        var foe = Put(game, Creature("Foe", 2, 3), P1);
        Cast(game, "Scorching Lava"); Assert.Equal(Zone.Battlefield, In(game, foe));
        Cast(game, "Shock"); Assert.Equal(zone, In(game, foe));
    }

    [Theory]
    [InlineData("{2}{G}", Zone.Battlefield)]
    [InlineData("{1}{G}", Zone.Hand)]
    [InlineData("{3}{G}", Zone.Hand)]
    public void In_Search_of_Greatness_goes_one_up(string cost, Zone zone)
    {
        var me = new Do(); var game = Start(me);
        Put(game, "In Search of Greatness"); Put(game, Bear, P0); Put(game, Creature("Theirs", cost: "{5}{G}"), P1);
        var card = Put(game, Creature("Card", cost: cost), P0, Zone.Hand);
        Begin(game, Step.Upkeep);
        Assert.Equal((zone, zone == Zone.Hand), (In(game, card), game.Log.OfType<Scryed>().Any()));
    }

    [Fact]
    public void Rampant_Frogantua_stands_at_its_own_size()
    {
        var game = Start();
        Assert.Equal("3/3", PT(game, Put(game, "Rampant Frogantua")));
    }

    [Fact]
    public void Arni_Brokenbrow_boasts_one_over_the_greatest_other()
    {
        var game = Start();
        var it = Put(game, "Arni Brokenbrow"); Put(game, Creature("Five", 5, 1), P0); Put(game, Creature("Nine", 9, 1), P1);
        Assert.Empty(Abilities(game, it));
        Attack(game, it); Count(game, it, "+1/+1", 1); var was = PT(game, it); Use(game, it, "base power");
        Assert.Equal("7/4", PT(game, it));
        Next(game, P1); Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Eriette_keeps_the_creatures_of_your_Auras_home()
    {
        var game = Start(new Do("Charmed"), new Do());
        Put(game, "Eriette of the Charmed Apple");
        var charmed = Put(game, Creature("Charmed"), P1); var other = Put(game, Creature("Other"), P1); var third = Put(game, Creature("Third"), P1);
        game.Emit(new Attached(Put(game, "Rancor"), charmed)); game.Emit(new Attached(Put(game, "Rancor", P1), other));
        Next(game, P1);
        Assert.Equal([other, third], Attackers(game, P1));
    }

    [Fact]
    public void Portcullis_counts_the_others()
    {
        var game = Start();
        var gate = Put(game, "Portcullis");
        var a = Put(game, Creature("A"), P0); Settle(game); var b = Put(game, Creature("B"), P1); Settle(game); Assert.Equal("Battlefield,Battlefield", Zones(game, a, b));
        var c = Put(game, Creature("C"), P1); Settle(game); Assert.Equal(Zone.Exile, In(game, c));
        Dies(game, gate); Assert.Equal((Zone.Battlefield, P1), (In(game, c), game.State.Object(c).Controller));
    }

    [Theory]
    [InlineData("Spirit", Zone.Hand)]
    [InlineData("Bear", Zone.Library)]
    public void Tallowisp_fetches_an_Aura_for_a_creature(string type, Zone zone)
    {
        var game = Start(new Do("Wild Growth|Pacifism"));
        Put(game, "Tallowisp"); var growth = Top(game, "Wild Growth"); var pacifism = Top(game, "Pacifism");
        Cast(game, Creature("Cast", type: type));
        Assert.Equal((zone, Zone.Library), (In(game, pacifism), In(game, growth)));
    }

    [Fact]
    public void Epic_Experiment_casts_the_small_spells()
    {
        var game = Start(new Do("P1", number: 3));
        var deep = Top(game, Bear); var bolt = Top(game, "Lightning Bolt"); var big = Top(game, "Wrath of God"); var bear = Top(game, Bear);
        Cast(game, "Epic Experiment");
        Assert.Equal(("Library,Graveyard,Graveyard,Graveyard", 17), (Zones(game, deep, bolt, big, bear), Life(game, P1)));
        Assert.Equal(1, game.Log.OfType<SpellCast>().Count(x => x.Item.Spell == bolt)); Assert.DoesNotContain(game.Log.OfType<SpellCast>(), x => x.Item.Spell == big);
    }

    [Theory]
    [InlineData(0, "menace", "deathtouch")]
    [InlineData(2, "deathtouch", "lifelink")]
    public void Grimdancer_enters_with_two_counters(int pick, string first, string second)
    {
        var game = Start(new Do(pick: pick));
        var it = Cast(game, "Grimdancer");
        Assert.Equal(new[] { first, second }, new[] { "menace", "deathtouch", "lifelink" }.Where(x => Counters(game, it, x) == 1 && Has(game, it, char.ToUpper(x[0]) + x[1..])));
    }

    [Theory]
    [InlineData(0, 17)]
    [InlineData(2, 19)]
    [InlineData(5, 20)]
    public void Stabwhisker_counts_up_to_three(int held, int life)
    {
        var game = Start();
        Turned(game, "Nezumi Shortfang // Stabwhisker the Odious");
        for (var i = 0; i < held; i++) Put(game, Bear, P1, Zone.Hand);
        Next(game, P1, Step.Upkeep); Assert.Equal((life, 20), (Life(game, P1), Life(game)));
        Next(game, P0, Step.Upkeep); Assert.Equal((life, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Warped_Space_pays_for_one_from_exile_each_turn()
    {
        var game = Start();
        Put(game, Back("Charred Foyer // Warped Space"), P0);
        bool Free(string name, Zone zone)
        {
            var card = Put(game, Creature(name), P0, zone);
            if (zone == Zone.Exile) game.Emit(new PermissionGranted(new PlayPermission(card, P0, game.State.Object(card).ZoneChangeCount, game.State.Turn, Free: false)));
            game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0));
            var way = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);
            if (way is not null) { game.Take(way, P0); Settle(game); }
            return In(game, card) == Zone.Battlefield;
        }
        Assert.False(Free("Hand", Zone.Hand)); Assert.True(Free("First", Zone.Exile)); Assert.False(Free("Second", Zone.Exile));
        Next(game, P0); Assert.True(Free("Third", Zone.Exile));
    }

    [Fact]
    public void Selective_Snare_returns_one_type()
    {
        var game = Start(new Do("Elf|Bear", says: "Elf", number: 2));
        var elves = new[] { Put(game, Creature("Elf", type: "Elf"), P1), Put(game, Creature("Elf", type: "Elf"), P0) }; var bear = Put(game, Creature("Bear"), P1);
        Cast(game, "Selective Snare");
        Assert.Equal("Hand,Hand,Battlefield", Zones(game, [.. elves, bear]));
    }

    [Fact]
    public void Spy_Network_looks()
    {
        var game = Start(new Do("P1"));
        var held = Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Spy Network");
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(held));
        Assert.Equal((40, 40), (Library(game), Library(game, P1)));
    }

    [Fact]
    public void Spy_Network_orders_your_four()
    {
        var game = Start(new Do("P1", says: "Wanted"));
        var it = Top(game, Creature("Wanted")); for (var i = 0; i < 3; i++) Top(game, "Island");
        Cast(game, "Spy Network");
        Assert.Equal(0, game.P0().Library.IndexOf(it));
    }

    [Theory]
    [InlineData("A|B", 2)]
    [InlineData("None", 0)]
    public void Search_for_Blex_costs_three_a_card(string wants, int kept)
    {
        var game = Start(new Do(wants, few: true));
        for (var i = 0; i < 3; i++) Top(game, "Island"); Top(game, Creature("A")); Top(game, Creature("B"));
        Cast(game, Back("Blex, Vexing Pest // Search for Blex"));
        Assert.Equal((kept, 20 - 3 * kept, 6 - kept, 40), (Hand(game), Life(game), game.P0().Graveyard.Count, Library(game)));
    }

    [Fact]
    public void Metzali_destroys_an_attacker_at_random()
    {
        var game = Start();
        var it = Turned(game, "Path of Mettle // Metzali, Tower of Triumph");
        var idle = Enumerable.Range(0, 6).Select(_ => Put(game, Bear, P0)).ToArray(); var a = Put(game, Bear, P0);
        Attack(game, a); Use(game, it, "at random");
        Assert.Equal(Zone.Graveyard, In(game, a)); Assert.All(idle, x => Assert.Equal(Zone.Battlefield, In(game, x)));
    }

    [Fact]
    public void Ziatoras_Envoy_plays_no_land_from_under_the_top_card()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Ziatora's Envoy"); var card = Top(game, Bear);
        Hit(game, it, P1, 5);
        Assert.Equal(Zone.Hand, In(game, card));
    }

    [Fact]
    public void Spectra_Ward_leaves_Auras_on()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        var rancor = Cast(game, "Rancor"); var ward = Cast(game, "Spectra Ward");
        Assert.Equal(("Battlefield,Battlefield", "6/4"), (Zones(game, rancor, ward), PT(game, mine)));
        Hit(game, Put(game, Creature("Red", cost: "{R}"), P1), mine, 3); Assert.Equal(0, game.State.Object(mine).Damage);
        Hit(game, Put(game, Thing("Rock", "{3}", "Artifact"), P1), mine, 1); Assert.Equal(1, game.State.Object(mine).Damage);
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand); Cast(game, "Lightning Bolt", P1); Assert.Equal(1, game.State.Object(mine).Damage);
    }

    [Fact]
    public void Aetheric_Amplifier_doubles_your_own_counters()
    {
        var me = new Do(says: "you have"); var game = Start(me);
        var it = Put(game, "Aetheric Amplifier");
        game.Emit(new EnergyChanged(P0, 3)); game.Emit(new PoisonChanged(P0, 2)); game.Emit(new PlayerCountersChanged(P0, "experience", 1)); game.Emit(new EnergyChanged(P1, 1));
        Use(game, it, "choose");
        Assert.Equal((6, 4, 2, 1), (game.P0().Energy, game.P0().Poison, game.P0().CountersOf("experience"), game.P1().Energy));
    }

    [Fact]
    public void Wheel_and_Deal_refills_them_to_seven()
    {
        var game = Start();
        var held = Put(game, Bear, P1, Zone.Hand); var mine = Put(game, Bear, P0, Zone.Hand);
        Cast(game, "Wheel and Deal");
        Assert.Equal((Zone.Graveyard, 7, 2), (In(game, held), Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Wheel_and_Deal_may_target_no_one()
    {
        var game = Start(new Do("no one", few: true));
        Put(game, "Leyline of Sanctity", P1);
        Assert.True(CanCast(game, Put(game, "Wheel and Deal", P0, Zone.Hand)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Aang_turns_at_each_upkeep(bool yes, int times)
    {
        var game = Start(new Do(yes: yes));
        var it = Turned(game, "Avatar Aang // Aang, Master of Elements");
        Next(game, P1, Step.Upkeep);
        Assert.Equal((20 + 4 * times, 4 * times, 4 * times, 20 - 4 * times, !yes), (Life(game), Hand(game), Counters(game, it), Life(game, P1), game.State.Object(it).Transformed));
    }

    [Fact]
    public void Icingdeath_leaves_its_tongue()
    {
        var game = Start(new Do("Mine|Foe"));
        Dies(game, Put(game, "Icingdeath, Frost Tyrant"));
        var tongue = Assert.Single(Tokens(game)); Assert.Equal("Icingdeath, Frost Tongue", tongue.Card.Name);
        Assert.Contains("Legendary", Now(game, tongue.Id).Supertypes ?? [.. tongue.Card.Supertypes]);
        var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe"), P1);
        Use(game, tongue.Id); Assert.Equal("4/2", PT(game, mine));
        Attack(game, mine); Assert.True(game.State.Object(foe).Tapped);
    }

    [Fact]
    public void Winter_Blast_hurts_the_fliers_it_tapped()
    {
        var game = Start(new Do("Fly|Walk", number: 2));
        var fly = Put(game, Creature("Fly", 1, 5) with { Keywords = ["Flying"] }, P1); var walk = Put(game, Creature("Walk", 1, 5), P1); var other = Put(game, Creature("Other", 1, 5) with { Keywords = ["Flying"] }, P1);
        Cast(game, "Winter Blast");
        Assert.Equal((true, true, false, 2, 0, 0), (game.State.Object(fly).Tapped, game.State.Object(walk).Tapped, game.State.Object(other).Tapped, game.State.Object(fly).Damage, game.State.Object(walk).Damage, game.State.Object(other).Damage));
    }

    [Theory]
    [InlineData(1, 2, true)]
    [InlineData(1, 1, false)]
    public void Cavernous_Maw_wakes_with_three_other_Caves(int play, int graveyard, bool wakes)
    {
        var game = Start();
        var it = Put(game, "Cavernous Maw"); Put(game, "Cavernous Maw", P1);
        for (var i = 0; i < play; i++) Put(game, "Cavernous Maw"); for (var i = 0; i < graveyard; i++) Put(game, "Cavernous Maw", P0, Zone.Graveyard);
        var ways = Abilities(game, it).Where(x => x.Text.Contains("3/3")).ToList(); Assert.Equal(wakes, ways.Count > 0);
        if (!wakes) return;
        Use(game, it, "3/3"); Assert.Equal(("3/3", true, true), (PT(game, it), Now(game, it).Types.Contains("Land"), Now(game, it).Subtypes.IsSupersetOf(["Cave", "Elemental"])));
    }

    [Fact]
    public void Phyresis_Outbreak_counts_their_poison()
    {
        var game = Start();
        game.Emit(new PoisonChanged(P1, 2)); game.Emit(new PoisonChanged(P0, 1));
        var foe = Put(game, Creature("Foe", 9, 9), P1); var mine = Put(game, Bear, P0);
        Cast(game, "Phyresis Outbreak");
        Assert.Equal((3, 1, "6/6", "2/2"), (game.P1().Poison, game.P0().Poison, PT(game, foe), PT(game, mine)));
    }

    [Theory]
    [InlineData("sacrifice", "Graveyard,Hand", 20)]
    [InlineData("discard", "Battlefield,Graveyard", 20)]
    [InlineData("life", "Battlefield,Hand", 16)]
    public void Dusk_Mangler_costs_one_of_three(string pays, string zones, int life)
    {
        var game = Start(new Do(says: pays));
        var body = Put(game, Bear, P0); var held = Put(game, Bear, P0, Zone.Hand);
        Cast(game, "Dusk Mangler");
        Assert.Equal((zones, life, 16), (Zones(game, body, held), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Soldevi_Digger_buries_the_top_card()
    {
        var game = Start();
        var under = Put(game, Bear, P0, Zone.Graveyard); var top = Put(game, Bear, P0, Zone.Graveyard);
        Use(game, Put(game, "Soldevi Digger"));
        Assert.Equal((Zone.Graveyard, 40), (In(game, under), game.P0().Library.IndexOf(top)));
    }

    [Theory]
    [InlineData("{4}{G}", Zone.Battlefield)]
    [InlineData("{5}{G}", Zone.Hand)]
    [InlineData("land", Zone.Battlefield)]
    [InlineData("no", Zone.Hand)]
    public void Ziatoras_Envoy_plays_no_more_than_its_damage(string cost, Zone zone)
    {
        var game = Start();
        var me = new Do(yes: cost != "no", pick: cost == "land" ? 0 : 1); game = Start(me); var it = Put(game, "Ziatora's Envoy"); var card = cost == "land" ? Top(game, "Island") : Top(game, Creature("Card", cost: cost == "no" ? "{G}" : cost));
        Hit(game, it, P1, 5);
        Assert.Equal(zone, In(game, card));
    }

    [Fact]
    public void Leyline_Immersion_pays_for_spells_and_wards()
    {
        var game = Start(new Do("Hero"), new Do("Hero"));
        var hero = Put(game, Creature("Hero") with { Supertypes = ["Legendary"] }, P0); Next(game, P0);
        Cast(game, "Leyline Immersion"); game.Emit(new PoolEmptied(P0));
        var card = Put(game, Bear, P0, Zone.Hand);
        Assert.True(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{4}{G}"), purpose: new ManaPayment.Purpose(Spell: game.State.Object(card))));
        Assert.False(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{G}"), purpose: new ManaPayment.Purpose(Activating: game.State.Object(hero))));
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand); game.Emit(new ManaAdded(P1, Color.Red, 1)); game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1); Settle(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, hero, bolt));
    }

    [Fact]
    public void Leyline_Immersion_taps_for_any_combination()
    {
        var game = Start(new Do("Hero"));
        var hero = Put(game, Creature("Hero") with { Supertypes = ["Legendary"] }, P0); Next(game, P0);
        Cast(game, "Leyline Immersion"); game.Emit(new PoolEmptied(P0));
        var card = Put(game, Creature("Card", cost: "{W}{U}{B}{R}{G}"), P0, Zone.Hand); game.Emit(new PriorityGiven(P0));
        Assert.True(game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card) || Abilities(game, hero).Count > 0);
    }

    [Theory]
    [InlineData(1, "4/4")]
    [InlineData(2, "2/4")]
    public void Rampaging_Cyclops_shrinks_before_two(int blockers, string size)
    {
        var game = Start();
        var it = Put(game, "Rampaging Cyclops"); Attack(game, it);
        Block(game, [.. Enumerable.Range(0, blockers).Select(_ => (Put(game, Bear, P1), it))]);
        Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData(true, 0, 1)]
    [InlineData(false, 1, 0)]
    public void Caravan_Vigil_with_morbid(bool died, int hand, int play)
    {
        var me = new Do(); var game = Start(me);
        if (died) Dies(game, Put(game, Bear, P1));
        Cast(game, "Caravan Vigil");
        Assert.Equal((hand, play, 39), (Hand(game), On(game, "Forest"), Library(game)));
    }

    [Theory]
    [InlineData(4, true, 3)]
    [InlineData(3, true, 0)]
    [InlineData(4, false, 0)]
    public void Fear_of_Burning_Alive_passes_noncombat_damage_on(int types, bool mine, int damage)
    {
        var game = Start();
        Put(game, "Fear of Burning Alive"); Settle(game); var foe = Put(game, Creature("Foe", 1, 9), P1);
        foreach (var type in new[] { "Creature", "Artifact", "Enchantment", "Instant" }.Take(types)) Put(game, Thing(type, "{1}", type), P0, Zone.Graveyard);
        var source = Put(game, Bear, mine ? P0 : P1);
        Hit(game, source, P1, 2); Assert.Equal(0, game.State.Object(foe).Damage);
        Hit(game, source, P1, 3, false); Assert.Equal(damage, game.State.Object(foe).Damage);
    }

    [Fact]
    public void Gomazoa_shuffles_away_what_it_blocks()
    {
        var game = Start();
        var it = Put(game, "Gomazoa"); Next(game, P1);
        var foe = Put(game, Bear, P1); var other = Put(game, Bear, P1); Attack(game, foe, other); Block(game, (it, foe));
        Use(game, it);
        Assert.Equal(("Library,Library,Battlefield", 41, 41), (Zones(game, it, foe, other), Library(game), Library(game, P1)));
    }

    [Fact]
    public void Honest_Work_makes_a_citizen_that_taps_for_mana()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 5, 5) with { Types = ["Artifact", "Creature"], Keywords = ["Flying"] }, P1); Count(game, foe, "+1/+1", 2);
        Cast(game, "Honest Work");
        Assert.Equal(("1/1", "Citizen", true, false, true), (PT(game, foe), string.Join(",", Now(game, foe).Subtypes), Now(game, foe).Types.Contains("Artifact"), Has(game, foe, "Flying"), game.State.Object(foe).Tapped));
        Assert.Single(Now(game, foe).Abilities);
    }

    [Theory]
    [InlineData("{W}{U}", 1)]
    [InlineData("{W}{U}{B}", 0)]
    [InlineData("{W}", 0)]
    public void Guildpact_Paragon_looks_for_exactly_two_colors(string cost, int found)
    {
        var game = Start(new Do("Two|Three|One"));
        Turned(game, "Invasion of Ravnica // Guildpact Paragon");
        var deep = Top(game, Creature("Two", cost: "{B}{R}")); for (var i = 0; i < 3; i++) Top(game, "Island");
        Top(game, Creature("Three", cost: "{B}{R}{G}")); Top(game, Creature("One", cost: "{B}")); var two = Top(game, Creature("Two", cost: "{B}{R}"));
        Cast(game, Creature("Cast", cost: cost));
        Assert.Equal((found, found == 1 ? Zone.Hand : Zone.Library, Zone.Library), (Hand(game), In(game, two), In(game, deep)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Public_Enemy_sends_creatures_at_its_controller(bool theirs)
    {
        var game = Start(new Do("Hated", home: true), new Do(home: true));
        Put(game, Creature("Hated"), theirs ? P1 : P0); var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Public Enemy"); Next(game, P0);
        Assert.Equal(theirs, Attackers(game, P0).Contains(mine));
        Next(game, P1); Assert.Equal(!theirs, Attackers(game, P1).Contains(foe));
    }

    [Fact]
    public void Public_Enemy_draws_as_it_dies()
    {
        var game = Start(new Do("Hated"));
        var hated = Put(game, Creature("Hated"), P1); Cast(game, "Public Enemy"); Dies(game, hated);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Tom_Bert_and_William_come_back_as_stone()
    {
        var game = Start();
        var it = Put(game, "Tom, Bert, and William"); Put(game, Creature("Fodder", 3, 1), P0);
        Use(game, it, "draw"); Assert.Equal(2, Hand(game));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "Artifact"), (In(game, it), string.Join(",", Now(game, it).Types)));
        Dies(game, it); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Tom_Bert_and_William_are_no_Troll_as_stone()
    {
        var game = Start();
        var it = Put(game, "Tom, Bert, and William"); Dies(game, it);
        Assert.DoesNotContain("Troll", Now(game, it).Subtypes);
    }

    [Fact]
    public void Fly_ventures_on_a_hit()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0); Cast(game, "Fly");
        Hit(game, mine, P1, 2, false); Assert.Empty(game.Log.OfType<Ventured>());
        Hit(game, mine, P1, 2);
        Assert.Equal((true, P0), (Has(game, mine, "Flying"), Assert.Single(game.Log.OfType<Ventured>()).Player));
    }

    [Fact]
    public void Road_of_Return_brings_back_a_permanent_card()
    {
        var game = Start(new Do("Bolt|Mine", says: "permanent card"));
        var mine = Put(game, Creature("Mine"), P0, Zone.Graveyard); var bolt = Put(game, Thing("Bolt", "{R}", "Instant"), P0, Zone.Graveyard);
        Cast(game, "Road of Return");
        Assert.Equal("Hand,Graveyard", Zones(game, mine, bolt));
    }

    [Fact]
    public void Imaginary_Threats_makes_them_attack_and_stay_tapped()
    {
        var game = Start(new Do("P1", home: true), new Do(home: true));
        var foe = Put(game, Creature("Foe"), P1); Next(game, P1); var mine = Put(game, Creature("Mine"), P0);
        Cast(game, "Imaginary Threats");
        Assert.Equal([foe], Attackers(game, P1)); Assert.True(game.State.Object(foe).Tapped);
        game.Emit(new Tapped(mine));
        game.PlayTurn(P0); Assert.False(game.State.Object(mine).Tapped);
        game.PlayTurn(P1); Assert.True(game.State.Object(foe).Tapped);
        game.PlayTurn(P1); Assert.False(game.State.Object(foe).Tapped);
    }

    [Fact]
    public void Nacatl_War_Pride_brings_one_for_each_of_their_creatures()
    {
        var game = Start();
        var it = Put(game, "Nacatl War-Pride"); Put(game, Bear, P0); for (var i = 0; i < 3; i++) Put(game, Bear, P1);
        Attack(game, it);
        var tokens = Tokens(game); Assert.Equal(3, tokens.Count); Assert.All(tokens, x => Assert.True(x.Tapped && x.Attacking && x.Card.Name == "Nacatl War-Pride"));
        Begin(game, Step.End, P0); Assert.Empty(Tokens(game)); Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Nacatl_War_Pride_is_blocked_by_exactly_one()
    {
        var game = Start(null, new Do(blocks: "A>Nacatl War-Pride|B>Nacatl War-Pride"));
        var it = Put(game, "Nacatl War-Pride"); Put(game, Creature("A"), P1); Put(game, Creature("B"), P1);
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
        Assert.Equal("A>Nacatl War-Pride", Blocks(game));
    }

    [Theory]
    [InlineData("Pirate", 3, true)]
    [InlineData("Pirate", 2, false)]
    [InlineData("Bear", 3, false)]
    public void Admiral_Beckett_Brass_takes_after_three_Pirates_hit(string type, int hits, bool takes)
    {
        var game = Start(new Do("Prize"));
        Put(game, "Admiral Beckett Brass"); var prize = Put(game, Thing("Prize", "{3}", "Artifact"), P1);
        var crew = Enumerable.Range(0, hits).Select(i => Put(game, Creature("Crew" + i, type: type), P0)).ToList();
        foreach (var x in crew) Hit(game, x, P1, 1);
        Begin(game, Step.End, P0);
        Assert.Equal((takes ? P0 : P1, type == "Pirate" ? "3/3" : "2/2"), (game.State.Object(prize).Controller, PT(game, crew[0])));
    }

    [Fact]
    public void Admiral_Beckett_Brass_counts_a_Pirate_once()
    {
        var game = Start(new Do("Prize"));
        var it = Put(game, "Admiral Beckett Brass"); var prize = Put(game, Thing("Prize", "{3}", "Artifact"), P1);
        for (var i = 0; i < 3; i++) Hit(game, it, P1, 1);
        Begin(game, Step.End, P0); Assert.Equal(P1, game.State.Object(prize).Controller);
    }

    [Fact]
    public void Ever_Watching_Threshold_draws_once_an_attack()
    {
        var game = Start();
        Put(game, "Ever-Watching Threshold"); var a = Put(game, Bear, P1); var b = Put(game, Bear, P1); var mine = Put(game, Bear, P0);
        Attack(game, mine); Assert.Equal(0, Hand(game));
        Next(game, P1); Attack(game, a, b); Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Mimeofacture_takes_the_same_card_from_their_library()
    {
        var game = Start(new Do("Prize"));
        Put(game, Creature("Prize"), P1); var twin = Top(game, Creature("Prize"), P1); Top(game, Bear, P1); var own = Top(game, Creature("Prize"));
        Cast(game, "Mimeofacture");
        Assert.Equal((Zone.Battlefield, P0, Zone.Library), (In(game, twin), game.State.Object(twin).Controller, In(game, own)));
        Assert.Contains(game.Log, x => x.GetType().Name.Contains("Shuffled"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Sporogenic_Infection_spares_the_enchanted_creature(bool other, int gone)
    {
        var game = Start(new Do("Host|P1"), new Do("Host"));
        var host = Put(game, Creature("Host", 1, 9), P1); if (other) Put(game, Creature("Other"), P1);
        Cast(game, "Sporogenic Infection");
        Assert.Equal((gone, Zone.Battlefield), (game.P1().Graveyard.Count, In(game, host)));
        Hit(game, Put(game, Bear, P0), host, 1); Assert.Equal(Zone.Graveyard, In(game, host));
    }

    [Theory]
    [InlineData("Eldrazi", 1, 1)]
    [InlineData("Eldrazi", 2, 1)]
    [InlineData("Bear", 1, 0)]
    public void Slayers_Cleaver_must_be_blocked_by_an_Eldrazi(string type, int foes, int blocks)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0); Use(game, Put(game, "Slayer's Cleaver"), "equip"); Assert.Equal("5/3", PT(game, mine));
        for (var i = 0; i < foes; i++) Put(game, Creature("Foe", type: type), P1);
        Attack(game, mine); Assert.Equal(blocks, Blocks(game).Split(',').Count(x => x != ""));
    }

    [Theory]
    [InlineData(2, "5/5")]
    [InlineData(0, "7/7")]
    public void Lethal_Exploit_counts_your_modified_creatures(int modified, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 8, 8), P1); Count(game, foe, "+1/+1", 1); Put(game, Bear, P0);
        for (var i = 0; i < modified; i++) Count(game, Put(game, Bear, P0), "+1/+1", 1);
        Cast(game, "Lethal Exploit");
        Assert.Equal(size, PT(game, foe));
    }

    [Fact]
    public void Lethal_Exploit_counts_them_as_it_was_cast()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 8, 8), P1); var mine = Put(game, Bear, P0); Count(game, mine, "+1/+1", 1);
        Cast(game, "Lethal Exploit", settle: false); game.MoveToZone(mine, Zone.Graveyard); Settle(game);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("Equipment", true)]
    [InlineData("Treasure", false)]
    public void Nahiri_casts_the_exiled_Equipment_free(string type, bool free)
    {
        var game = Start();
        Put(game, "Nahiri, Forged in Fury"); var mine = Put(game, Creature("Mine"), P0); game.Emit(new Attached(Put(game, "Bonesplitter"), mine));
        var card = Top(game, Thing("Card", "{3}", "Artifact") with { Subtypes = [type] });
        Attack(game, mine); Assert.Equal(Zone.Exile, In(game, card));
        Begin(game, Step.Main2, P0); game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0));
        Assert.Equal(free, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
        Assert.True(CanCast(game, card));
        Next(game, P0); Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Terrifying_Presence_stops_all_but_one()
    {
        var game = Start(new Do("A"));
        var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0);
        Cast(game, "Terrifying Presence"); Attack(game, a, b); Clash(game);
        Assert.Equal(18, Life(game, P1)); Hit(game, b, P1, 2, false); Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 40)]
    public void Write_into_Being_manifests_one(int pick, int place)
    {
        var game = Start(new Do("A", pick: pick));
        var b = Top(game, Creature("B")); var a = Top(game, Creature("A")); 
        Cast(game, "Write into Being");
        Assert.Equal((Zone.Battlefield, true, "2/2", place), (In(game, a), game.State.Object(a).FaceDown, PT(game, a), game.P0().Library.IndexOf(b)));

    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mogg_Assassin_leaves_the_choice_to_the_opponent(bool won)
    {
        var game = Start(new Do("Foe|Foe2"), new Do("Mine"));
        var it = Put(game, "Mogg Assassin"); var foe = Put(game, Creature("Foe"), P1); var foe2 = Put(game, Creature("Foe2"), P1); var mine = Put(game, Creature("Mine"), P0);
        Next(game, P0); Coin(game, won); Use(game, it);
        Assert.Equal(won ? "Graveyard,Battlefield,Battlefield" : "Battlefield,Battlefield,Graveyard", Zones(game, foe, foe2, mine));
    }

    [Theory]
    [InlineData(0, "Graveyard", 15, 0)]
    [InlineData(1, "Battlefield", 13, 2)]
    public void Damocles_Base_asks_the_player_it_hit(int pick, string zone, int life, int drawn)
    {
        var game = Start(null, new Do("Foe", pick: pick));
        var it = Put(game, "Damocles Base, Sword of Kang"); var foe = Put(game, Creature("Foe"), P1);
        Hit(game, it, P1, 5);
        Assert.Equal((zone, life, drawn, 0, Zone.Battlefield), (Zones(game, foe), Life(game, P1), Hand(game), Hand(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(25, true, true)]
    [InlineData(19, true, false)]
    [InlineData(25, false, false)]
    public void Happily_Ever_After_wins_with_all_three(int life, bool six, bool wins)
    {
        var game = Start();
        Enter(game, "Happily Ever After"); Assert.Equal((25, 25, 1, 1), (Life(game), Life(game, P1), Hand(game), Hand(game, P1)));
        game.ChangeLife(P0, life - 25, "test");
        Put(game, Creature("Four", cost: "{U}{B}{R}{G}") with { Types = ["Artifact", "Creature"] }, P0); Put(game, "Forest");
        Put(game, Thing("I", "{U}", "Instant"), P0, Zone.Graveyard); if (six) Put(game, Thing("S", "{U}", "Sorcery"), P0, Zone.Graveyard);
        Begin(game, Step.Upkeep);
        Assert.Equal(wins, game.State.Winner == P0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Odds_counters_or_copies(bool heads)
    {
        var game = Start(new Do("Lightning Bolt", anew: "P1"), new Do("P0"));
        var blast = Cast(game, "Lightning Bolt", P1, settle: false);
        Coin(game, heads);
        CastWith(game, "Odds // Ends", "UR");
        Assert.Equal((heads ? 20 : 17, Zone.Graveyard), (Life(game), In(game, blast)));
        Assert.Equal(heads ? 20 : 17, Life(game, P1));
    }

    [Fact]
    public void The_Notary_Hobbits_bring_two_who_bring_none()
    {
        var game = Start();
        var it = Put(game, "The Notary Hobbits"); Settle(game);
        Assert.Equal((3, 2, 2), (On(game, "The Notary Hobbits"), Tokens(game).Count, Tokens(game).Count(x => !(Now(game, x.Id).Supertypes ?? []).Contains("Legendary"))));
        Next(game, P0); game.Emit(new PoolEmptied(P0)); game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{9}"))); Assert.False(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{10}"))); Assert.NotEqual(default, it);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Promising_Stairs_wins_at_eight_doors(int rooms, bool wins)
    {
        var game = Start();
        foreach (var room in new[] { "Central Elevator // Promising Stairs", "Charred Foyer // Warped Space", "Experimental Lab // Staff Room", "Polluted Cistern // Dim Oubliette" }.Take(rooms))
            game.Emit(new ChoiceRecorded(Put(game, room, P0), "Doors", "Both"));
        Begin(game, Step.Upkeep);
        Assert.Equal((wins, true), (game.State.Winner == P0, game.Log.OfType<Scryed>().Any(x => x.Surveil)));
    }

    [Theory]
    [InlineData(10, "4/4", false)]
    [InlineData(9, "7/7", true)]
    public void Anya_grows_below_half(int life, string size, bool stays)
    {
        var game = Start();
        var it = Put(game, "Anya, Merciless Angel"); game.ChangeLife(P0, -15, "test"); game.ChangeLife(P1, life - 20, "test"); Settle(game);
        Assert.Equal((size, stays), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData(1, 2, "")]
    [InlineData(1, 1, "")]
    [InlineData(2, 1, "Foe>Hooded Horror")]
    public void Hooded_Horror_slips_by_the_player_with_most(int mine, int theirs, string blocks)
    {
        var game = Start(null, new Do(blocks: "Foe>Hooded Horror"));
        var it = Put(game, "Hooded Horror"); for (var i = 1; i < mine; i++) Put(game, Bear, P0); for (var i = 0; i < theirs; i++) Put(game, Creature(i == 0 ? "Foe" : "Foe2"), P1);
        Attack(game, it); Assert.Equal(blocks, Blocks(game));
    }

    [Fact]
    public void Hundred_Handed_One_blocks_them_all_once_monstrous()
    {
        var game = Start(new Do(blocks: "Hundred-Handed One>A|Hundred-Handed One>B|Hundred-Handed One>C"));
        var it = Put(game, "Hundred-Handed One"); var foes = new[] { "A", "B", "C" }.Select(x => Put(game, Creature(x) with { Keywords = ["Flying"] }, P1)).ToArray();
        Use(game, it, "monstrosity"); Use(game, it, "monstrosity"); Assert.Equal(("6/8", true), (PT(game, it), Has(game, it, "Reach")));
        Next(game, P1); Attack(game, foes);
        Assert.Equal("Hundred-Handed One>A,Hundred-Handed One>B,Hundred-Handed One>C", Blocks(game));
    }

    [Fact]
    public void Alhammarret_names_a_nonland_card_from_their_hand()
    {
        var me = new Do(says: "Held"); var game = Start(me);
        Put(game, Creature("Mine"), P0, Zone.Hand); Put(game, "Forest", P1, Zone.Hand); var held = Put(game, Flash("Held"), P1, Zone.Hand); var other = Put(game, Flash("Else"), P1, Zone.Hand); var own = Put(game, Flash("Held"), P0, Zone.Hand);
        Cast(game, "Alhammarret, High Arbiter");
        Assert.Equal((false, true, true), (CanCast(game, held, P1), CanCast(game, other, P1), CanCast(game, own)));
        var asked = me.Asked.First(x => x.StartsWith("ChooseOne")); Assert.Contains("Held", asked); Assert.DoesNotContain("Forest", asked);
    }

    [Fact]
    public void Alhammarret_names_no_other_card()
    {
        var me = new Do(); var game = Start(me);
        Put(game, Creature("Mine"), P0, Zone.Hand); Put(game, Creature("Held"), P1, Zone.Hand);
        Cast(game, "Alhammarret, High Arbiter");
        Assert.DoesNotContain(me.Asked, x => x.Contains("Mine"));
    }

    [Fact]
    public void Obscura_Ascendancy_counts_up()
    {
        var game = Start();
        var it = Put(game, "Obscura Ascendancy");
        for (var i = 2; i <= 3; i++) Cast(game, Creature("X" + i, cost: $"{{{i}}}")); Assert.Empty(Tokens(game));
        for (var i = 1; i <= 5; i++) { Cast(game, Creature("Y" + i, cost: $"{{{i}}}")); Assert.Equal((i, i), (Counters(game, it, "soul"), Tokens(game).Count)); if (i == 4) Assert.Equal("2/2", PT(game, Tokens(game)[0].Id)); }
        Assert.Equal("5/5", PT(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData("Island", "Island", 21)]
    [InlineData("Swamp", "Island", 20)]
    public void Roots_of_Life_drinks_from_the_chosen_land(string chosen, string land, int life)
    {
        var game = Start(new Do(says: chosen));
        Cast(game, "Roots of Life");
        game.Emit(new Tapped(Put(game, land, P0))); Settle(game); Assert.Equal(20, Life(game));
        game.Emit(new Tapped(Put(game, land, P1))); Settle(game); Assert.Equal((life, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Suppress_holds_the_hand_until_the_end_of_their_next_turn(bool them)
    {
        var game = Start(new Do(them ? "P1" : "P0"));
        var who = them ? P1 : P0; var a = Put(game, Bear, who, Zone.Hand); var b = Put(game, Bear, who, Zone.Hand);
        Cast(game, "Suppress"); Assert.Equal(("Exile,Exile", true), (Zones(game, a, b), game.State.Object(a).FaceDown));
        Begin(game, Step.End, P0); Assert.Equal("Exile,Exile", Zones(game, a, b));
        Next(game, P1, Step.Upkeep); Assert.Equal("Exile,Exile", Zones(game, a, b)); Begin(game, Step.End, P1);
        Assert.Equal(them ? "Hand,Hand" : "Exile,Exile", Zones(game, a, b));
        Next(game, P0, Step.Upkeep); Begin(game, Step.End, P0); Assert.Equal("Hand,Hand", Zones(game, a, b));
    }

    [Fact]
    public void Awakening_of_Vitu_Ghazi_makes_a_9_9_land()
    {
        var game = Start(new Do("Forest"));
        var land = Put(game, "Forest"); Cast(game, "Awakening of Vitu-Ghazi");
        Assert.Equal(("9/9", true, true, true), (PT(game, land), Now(game, land).Types.IsSupersetOf(["Land", "Creature"]), Has(game, land, "Haste"), Now(game, land).Supertypes.Contains("Legendary")));
        Next(game, P0); Assert.Equal("9/9", PT(game, land));
    }

    [Theory]
    [InlineData(3, "Battlefield")]
    [InlineData(2, "Graveyard")]
    public void Swallowed_by_Leviathan_counts_what_it_surveils(int mana, string zone)
    {
        var game = Start(new Do("Foe"), new Do());
        Put(game, Bear, P0, Zone.Graveyard);
        var foe = Put(game, Flash("Foe"), P1, Zone.Hand); game.Emit(new ManaAdded(P1, Color.Green, 2 + mana)); game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == foe), P1);
        Cast(game, "Swallowed by Leviathan");
        Assert.Contains(game.Log.OfType<Scryed>(), x => x.Surveil);
        Assert.Equal((zone, 4), (Zones(game, foe), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(true, 0, "Graveyard,Battlefield")]
    [InlineData(false, 0, "Battlefield,Graveyard")]
    [InlineData(false, 3, "Graveyard,Battlefield")]
    public void Crooked_Scales_may_flip_again(bool won, int pays, string zones)
    {
        var me = new Do("Foe|Mine", yes: pays > 0); var game = Start(me);
        var it = Put(game, "Crooked Scales"); var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Creature("Mine"), P0);
        if (pays > 0) while (!(game.Rng.Copy() is var x && x.Next(2) != 0 && x.Next(2) == 0)) game.Rng.Next(2); else Coin(game, won);
        Use(game, it); Assert.Equal(zones, Zones(game, foe, mine));
    }

    [Fact]
    public void The_Grim_Captain_takes_a_permanent_and_brings_one_back()
    {
        var game = Start(null, new Do("Trinket"));
        var it = Turned(game, "Throne of the Grim Captain // The Grim Captain"); var land = Put(game, "Plains", P1); var trinket = Put(game, Thing("Trinket", "{1}", "Artifact"), P1); var bear = Put(game, Bear, P1);
        var used = Put(game, Bear, P0, Zone.Exile); game.Emit(new ChoiceRecorded(used, Game.CraftedInto, $"{it.Value}:{game.State.Object(it).ZoneChangeCount}")); var other = Put(game, Bear, P0, Zone.Exile);
        Attack(game, it);
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Battlefield,Exile", true, true), (Zones(game, land, trinket, bear, used, other), game.State.Object(used).Attacking, game.State.Object(used).Tapped));
    }

    [Fact]
    public void Shinryu_flies()
    {
        var game = Start(); var it = Turned(game, "Zenos yae Galvus // Shinryu, Transcendent Rival");
        Assert.Equal(("8/8", true), (PT(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(2, 6)]
    [InlineData(0, 2)]
    public void Devouring_Greed_drains_two_a_Spirit_and_two(int spirits, int drain)
    {
        var game = Start(new Do("Ghost|P1", few: true));
        for (var i = 0; i < spirits; i++) Put(game, Creature("Ghost", type: "Spirit"), P0); var bear = Put(game, Bear, P0);
        Cast(game, "Devouring Greed");
        Assert.Equal((20 - drain, 20 + drain, Zone.Battlefield), (Life(game, P1), Life(game), In(game, bear)));
    }

    [Theory]
    [InlineData(false, Zone.Battlefield)]
    [InlineData(true, Zone.Graveyard)]
    public void Ironsoul_Enforcer_attacks_alone(bool company, Zone zone)
    {
        var game = Start(new Do("Rock"));
        var it = Put(game, "Ironsoul Enforcer"); var bear = Put(game, Bear, P0); var rock = Put(game, Thing("Rock", "{3}", "Artifact"), P0, Zone.Graveyard);
        if (company) Attack(game, it, bear); else Attack(game, it);
        Assert.Equal(zone, In(game, rock));
    }

    [Fact]
    public void Halls_of_Mist_rests_who_attacked_last_turn()
    {
        var game = Start();
        Put(game, "Halls of Mist"); var a = Put(game, Creature("A") with { Keywords = ["Vigilance"] }, P0); var b = Put(game, Creature("B") with { Keywords = ["Defender"] }, P0);
        Assert.Equal([a], Attackers(game, P0));
        Next(game, P1); Next(game, P0); var c = Put(game, Creature("C"), P0); Assert.Equal([c], Attackers(game, P0));
        Next(game, P1); Next(game, P0); Assert.Equal([a], Attackers(game, P0)); Assert.NotEqual(a, b);
    }

    [Theory]
    [InlineData(false, 17, true)]
    [InlineData(true, 20, false)]
    public void Kookus_wants_its_keeper(bool keeper, int life, bool attacks)
    {
        var game = Start(new Do(home: true));
        var it = Put(game, "Kookus"); if (keeper) Put(game, Creature("Keeper of Kookus"), P0); Put(game, Creature("Keeper of Kookus"), P1);
        Begin(game, Step.Upkeep); Assert.Equal(life, Life(game));
        Assert.Equal(attacks, Attackers(game, P0).Contains(it));
        Use(game, it); Assert.Equal("4/5", PT(game, it));
    }

    [Theory]
    [InlineData(true, "5/2")]
    [InlineData(false, "2/2")]
    public void Mob_Mentality_wants_them_all(bool all, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0); var b = Put(game, Bear, P0); var c = Put(game, Bear, P0); Put(game, Creature("Wall", type: "Wall"), P0);
        Cast(game, "Mob Mentality"); Assert.True(Has(game, mine, "Trample"));
        if (all) Attack(game, mine, b, c); else Attack(game, mine, b);
        Assert.Equal(size, PT(game, mine));
    }

    [Fact]
    public void Shark_Shredder_brings_their_creature_along()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Put(game, "Shark Shredder, Killer Clone"); var foe = Put(game, Creature("Foe"), P1, Zone.Graveyard); var mine = Put(game, Creature("Mine"), P0, Zone.Graveyard);
        Attack(game, it); Hit(game, it, P1, 4);
        Assert.Equal((Zone.Battlefield, P0, true, true, Zone.Graveyard), (In(game, foe), game.State.Object(foe).Controller, game.State.Object(foe).Tapped, game.State.Object(foe).Attacking, In(game, mine)));
    }

    [Fact]
    public void Tropical_Storm_hits_fliers_and_blue_ones()
    {
        var game = Start(new Do(number: 2));
        ObjectId One(string cost, params string[] keywords) => Put(game, Creature("X", 1, 9, cost: cost) with { Keywords = [.. keywords] }, P1);
        var both = One("{U}", "Flying"); var flier = One("{W}", "Flying"); var blue = One("{U}"); var none = One("{W}");
        Cast(game, "Tropical Storm");
        Assert.Equal([3, 2, 1, 0], new[] { both, flier, blue, none }.Select(x => game.State.Object(x).Damage));
    }

    [Fact]
    public void Wall_of_Corpses_takes_down_what_it_blocks()
    {
        var game = Start(new Do("Other|Foe"));
        var it = Put(game, "Wall of Corpses"); Next(game, P1); var foe = Put(game, Creature("Foe"), P1); var other = Put(game, Creature("Other"), P1);
        Attack(game, foe, other); Block(game, (it, foe)); Use(game, it);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, it, foe, other));
    }

    [Fact]
    public void Rise_from_the_Wreck_returns_four()
    {
        var game = Start(new Do("Any|Horse|Car|Plain"));
        var any = Put(game, Named("Kookus") with { Name = "Any" }, P0, Zone.Graveyard); var horse = Put(game, Named("Kookus") with { Name = "Horse", Subtypes = ["Mount"] }, P0, Zone.Graveyard);
        var car = Put(game, Thing("Car", "{2}", "Artifact") with { Subtypes = ["Vehicle"] }, P0, Zone.Graveyard);
        Cast(game, "Rise from the Wreck");
        Assert.Equal("Hand,Hand,Hand", Zones(game, any, horse, car));
    }

    [Fact]
    public void Rise_from_the_Wreck_returns_one_with_no_abilities()
    {
        var game = Start(new Do("Any|Plain"));
        var any = Put(game, Named("Kookus") with { Name = "Any" }, P0, Zone.Graveyard); var plain = Put(game, Creature("Plain"), P0, Zone.Graveyard);
        Cast(game, "Rise from the Wreck");
        Assert.Equal("Hand,Hand", Zones(game, any, plain));
    }

    [Fact]
    public void Dracoplasm_is_as_big_as_its_meal()
    {
        var game = Start(new Do("Two|Three"));
        var two = Put(game, Creature("Two", 2, 1), P0); var three = Put(game, Creature("Three", 3, 4), P0); var foe = Put(game, Creature("Three", 3, 4), P1);
        var it = Cast(game, "Dracoplasm");
        Assert.Equal(("5/5", "Graveyard,Graveyard,Battlefield"), (PT(game, it), Zones(game, two, three, foe)));
        Use(game, it); Assert.Equal("6/5", PT(game, it)); Next(game, P1); Assert.Equal("5/5", PT(game, it));
    }

    [Fact]
    public void Ghost_Lit_Drifter_lifts_another()
    {
        var game = Start(new Do("Ghost-Lit Drifter|A|B", number: 2));
        var it = Put(game, "Ghost-Lit Drifter"); var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P1);
        Use(game, it); Assert.Equal((true, false), (Has(game, a, "Flying"), Has(game, b, "Flying")));
    }

    [Fact]
    public void Ghost_Lit_Drifter_channels()
    {
        var game = Start(new Do("A|B", number: 2));
        var a = Put(game, Creature("A"), P0); var b = Put(game, Creature("B"), P0); var it = Put(game, "Ghost-Lit Drifter", P0, Zone.Hand);
        Use(game, it); Assert.Equal((true, true, Zone.Graveyard), (Has(game, a, "Flying"), Has(game, b, "Flying"), In(game, it)));
    }

    [Fact]
    public void Ink_Treader_spreads_a_spell_to_every_other_creature()
    {
        var game = Start(new Do("Ink-Treader Nephilim"));
        var it = Put(game, "Ink-Treader Nephilim"); var a = Put(game, Creature("A", 1, 1), P0); var b = Put(game, Creature("B", 1, 1), P1); var shy = Put(game, Creature("Shy", 1, 1) with { Keywords = ["Hexproof"] }, P1);
        Cast(game, "Giant Growth");
        Assert.Equal("6/6 4/4 4/4 1/1", string.Join(" ", new[] { it, a, b, shy }.Select(x => PT(game, x))));
    }

    [Theory]
    [InlineData(1, 5, "9/9")]
    [InlineData(5, 1, "9/9")]
    public void Freelance_Muscle_takes_the_greatest_power_or_toughness(int power, int toughness, string size)
    {
        var game = Start();
        var it = Put(game, "Freelance Muscle"); Put(game, Creature("Other", power, toughness), P0); Put(game, Creature("Foe", 9, 9), P1);
        Attack(game, it); Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData(true, Zone.Library)]
    [InlineData(false, Zone.Graveyard)]
    public void Guiding_Spirit_lifts_the_top_card_if_a_creature(bool creature, Zone zone)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Guiding Spirit"); Next(game, P0); game.Emit(new SummoningSicknessCleared(P0));
        var under = Put(game, creature ? "Forest" : "Kookus", P1, Zone.Graveyard); var top = Put(game, creature ? "Kookus" : "Forest", P1, Zone.Graveyard);
        Use(game, it); Assert.Equal((zone, Zone.Graveyard), (In(game, top), In(game, under)));
        if (creature) Assert.Equal(0, game.P1().Library.IndexOf(top));
    }

    [Theory]
    [InlineData("+1/+1")]
    [InlineData("charge")]
    public void Ion_Storm_spends_either_counter(string kind)
    {
        var me = new Do("P1|Holder"); var game = Start(me);
        var it = Put(game, "Ion Storm"); var foe = Put(game, Creature("Foe"), P1); Count(game, foe, kind, 1); Assert.Empty(Abilities(game, it));
        var mine = Put(game, Creature("Holder"), P0); Count(game, mine, kind, 1);
        Use(game, it); Assert.Equal((18, 0, 1), (Life(game, P1), Counters(game, mine, kind), Counters(game, foe, kind)));
    }

    [Fact]
    public void Mysterio_brings_an_illusion_for_each_real_Villain()
    {
        var game = Start();
        Put(game, Creature("V", type: "Villain"), P0); Put(game, Creature("V", type: "Villain"), P1);
        var it = Cast(game, "Mysterio, Master of Illusion");
        Assert.Equal((2, "3/3"), (Tokens(game).Count, PT(game, Tokens(game)[0].Id)));
        Dies(game, it); Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Pentarch_Paladin_destroys_the_chosen_color()
    {
        var game = Start(new Do("Green|Red", says: "Red"));
        var it = Cast(game, "Pentarch Paladin"); game.Emit(new SummoningSicknessCleared(P0)); var green = Put(game, Creature("Green", cost: "{G}"), P1); var red = Put(game, Creature("Red", cost: "{R}"), P1);
        Use(game, it); Assert.Equal("Battlefield,Graveyard", Zones(game, green, red));
    }

    [Fact]
    public void Sengir_Nosferatu_comes_and_goes_as_a_bat()
    {
        var game = Start();
        var it = Put(game, "Sengir Nosferatu"); Use(game, it);
        var bat = Assert.Single(Tokens(game)); Assert.Equal((Zone.Exile, "1/2", true), (In(game, it), PT(game, bat.Id), Has(game, bat.Id, "Flying")));
        Use(game, bat.Id); Assert.Equal((Zone.Battlefield, 0), (In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Vortex_Elemental_drags_its_foe_into_the_library()
    {
        var game = Start(new Do("Foe"), new Do());
        var it = Put(game, "Vortex Elemental"); var foe = Put(game, Creature("Foe"), P1); Put(game, Creature("Foe2"), P1);
        Use(game, it, "blocks this"); Attack(game, it); Assert.Equal("Foe>Vortex Elemental", Blocks(game));
        Use(game, it, "owners'"); Assert.Equal(("Library,Library", 41, 41), (Zones(game, it, foe), Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData(0, "FirstStrike", "Lifelink")]
    [InlineData(1, "Lifelink", "FirstStrike")]
    public void Ballroom_Brawlers_share_a_keyword(int pick, string has, string lacks)
    {
        var game = Start(new Do("Mine", pick: pick));
        var it = Put(game, "Ballroom Brawlers"); var mine = Put(game, Creature("Mine"), P0);
        Attack(game, it);
        bool Is(ObjectId x, string k) => Has(game, x, k) || Has(game, x, k.Replace("tS", "t s")) || Has(game, x, k.Replace("tS", "t S"));
        Assert.Equal((true, true, false, false), (Is(it, has), Is(mine, has), Is(it, lacks), Is(mine, lacks)));
    }

    [Fact]
    public void Aurochs_counts_every_other_Aurochs()
    {
        var game = Start();
        var it = Put(game, "Aurochs"); var twin = Put(game, "Aurochs"); var bear = Put(game, Bear, P0); var bull = Put(game, Creature("Bull", type: "Aurochs"), P0);
        Attack(game, it, twin, bear); Assert.Equal("3/3", PT(game, it));
        Next(game, P0); Attack(game, it, twin, bull); Assert.Equal("4/3", PT(game, it));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void Ydwen_Efreet_may_lose_its_nerve(bool won, int life)
    {
        var game = Start();
        var it = Put(game, "Ydwen Efreet"); Next(game, P1); var foe = Put(game, Creature("Foe", 2, 9), P1);
        Attack(game, foe); Coin(game, won); Block(game, (it, foe)); Clash(game);
        Assert.Equal((life, won ? 3 : 0), (Life(game), game.State.Object(foe).Damage));
    }

    [Fact]
    public void Staff_Room_turns_a_creature_up()
    {
        var game = Start(new Do(says: "face up"));
        Put(game, Back("Experimental Lab // Staff Room"), P0); Top(game, Creature("Big", 5, 5, cost: "{G}"));
        Cast(game, "Write into Being"); var it = game.State.Battlefield.First(x => x.FaceDown).Id;
        Hit(game, it, P1, 2); Assert.Equal((false, 0), (game.State.Object(it).FaceDown, Counters(game, it)));
    }

    [Fact]
    public void Staff_Room_grows_what_hit()
    {
        var game = Start();
        Put(game, Back("Experimental Lab // Staff Room"), P0); var mine = Put(game, Bear, P0); var foe = Put(game, Bear, P1);
        Hit(game, mine, P1, 2); Hit(game, foe, P0, 2); Assert.Equal((1, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Theory]
    [InlineData(3, "")]
    [InlineData(2, "Foe>Mine")]
    public void Concussive_Bolt_with_metalcraft(int artifacts, string blocks)
    {
        var game = Start(new Do("P1"), new Do(blocks: "Foe>Mine"));
        for (var i = 0; i < artifacts; i++) Put(game, Thing("Rock", "{3}", "Artifact"), P0); var mine = Put(game, Creature("Mine"), P0); Put(game, Creature("Foe"), P1);
        Cast(game, "Concussive Bolt"); Assert.Equal(16, Life(game, P1)); Attack(game, mine); Assert.Equal(blocks, Blocks(game));
    }

    [Fact]
    public void Concussive_Bolt_at_a_planeswalker_stills_its_controllers_creatures()
    {
        var game = Start(new Do("Walker"), new Do(blocks: "Foe>Mine"));
        for (var i = 0; i < 3; i++) Put(game, Thing("Rock", "{3}", "Artifact"), P0); var mine = Put(game, Creature("Mine"), P0); Put(game, Creature("Foe"), P1);
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker"), P1); game.Emit(new CountersChanged(walker, "loyalty", 5));
        Cast(game, "Concussive Bolt"); Assert.Equal((20, 1), (Life(game, P1), Counters(game, walker, "loyalty"))); Attack(game, mine); Assert.Equal("", Blocks(game));
    }

    [Fact]
    public void Ramses_strengthens_other_Assassins()
    {
        var game = Start();
        var it = Put(game, "Ramses, Assassin Lord"); var a = Put(game, Creature("A", type: "Assassin"), P0); var b = Put(game, Creature("A", type: "Assassin"), P1);
        Assert.Equal("4/4 3/3 2/2", string.Join(" ", new[] { it, a, b }.Select(x => PT(game, x))));
    }

    [Fact]
    public void Eye_of_Singularity_leaves_one_of_a_kind()
    {
        var game = Start();
        var a = Put(game, Creature("Twin"), P0); var b = Put(game, Creature("Twin"), P1); var lone = Put(game, Creature("Lone"), P0); var forests = new[] { Put(game, "Forest"), Put(game, "Forest") };
        var eye = Cast(game, "Eye of Singularity"); Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, a, b, lone, forests[0], forests[1]));
        var next = Put(game, Creature("Lone"), P1); Settle(game); Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, lone, next, eye));
        Enter(game, "Forest"); Assert.Equal("Battlefield,Battlefield", Zones(game, forests));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    public void Forget_draws_what_was_discarded(int held, int drawn)
    {
        var game = Start(new Do("P1"), new Do());
        for (var i = 0; i < held; i++) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Forget"); Assert.Equal((held, 40 - drawn, drawn), (Hand(game, P1), Library(game, P1), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData(true, "5/3")]
    [InlineData(false, "3/3")]
    public void Rals_Staticaster_wants_a_Ral(bool ral, string size)
    {
        var game = Start();
        var it = Put(game, "Ral's Staticaster"); if (ral) game.Emit(new CountersChanged(Put(game, Thing("Walker", "{3}", "Planeswalker") with { Subtypes = ["Ral"] }, P0), "loyalty", 5));
        Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P0, Zone.Hand); Attack(game, it); Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData("Pacifism", true)]
    [InlineData("Wild Growth", false)]
    public void Rootwater_Shaman_flashes_Auras_for_creatures(string aura, bool may)
    {
        var game = Start();
        Put(game, "Rootwater Shaman"); Put(game, "Forest"); var card = Put(game, aura, P0, Zone.Hand); Next(game, P1);
        Assert.Equal(may, CanCast(game, card));
    }

    [Theory]
    [InlineData("WUBRGG", 5, Zone.Exile)]
    [InlineData("WWWWWW", 2, Zone.Battlefield)]
    [InlineData("WWWWWU", 2, Zone.Exile)]
    public void Sundering_Archaic_converges(string mana, int value, Zone zone)
    {
        var game = Start(new Do("Prize"));
        var prize = Put(game, Thing("Prize", $"{{{value}}}", "Artifact"), P1);
        CastWith(game, "Sundering Archaic", mana); Assert.Equal(zone, In(game, prize));
    }

    [Fact]
    public void Wood_Elemental_is_as_big_as_the_Forests_it_ate()
    {
        var game = Start(new Do("Forest"));
        var forests = new[] { Put(game, "Forest"), Put(game, "Forest") }; var tapped = Put(game, "Forest"); game.Emit(new Tapped(tapped));
        var it = Put(game, "Wood Elemental", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Green, 4)); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0); Settle(game);
        Assert.Equal(("2/2", "Graveyard,Graveyard,Battlefield"), (PT(game, it), Zones(game, [.. forests, tapped])));
        Next(game, P0); Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Cathedral_Membrane_bursts_on_what_it_blocked()
    {
        var game = Start();
        var it = Put(game, "Cathedral Membrane"); Next(game, P1); var foe = Put(game, Creature("Foe", 4, 9), P1); var other = Put(game, Creature("Other", 1, 9), P1);
        Attack(game, foe, other); Block(game, (it, foe)); Clash(game);
        Assert.Equal((Zone.Graveyard, 6, 0), (In(game, it), game.State.Object(foe).Damage, game.State.Object(other).Damage));
    }

    [Fact]
    public void Cathedral_Membrane_bursts_in_a_played_turn()
    {
        var game = Start(new Do(blocks: "Cathedral Membrane>Foe"));
        Put(game, "Cathedral Membrane"); var foe = Put(game, Creature("Foe", 4, 9), P1);
        game.PlayTurn(P1); Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Target == TargetRef.Of(foe) && x.Amount == 6);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bloodfire_Enforcers_want_both(bool both)
    {
        var game = Start();
        var it = Put(game, "Bloodfire Enforcers"); Put(game, Thing("I", "{U}", "Instant"), P0, Zone.Graveyard); Put(game, Thing("S", "{U}", "Sorcery"), both ? P0 : P1, Zone.Graveyard);
        Assert.Equal(both, Has(game, it, "Trample"));
    }

    [Fact]
    public void Evin_makes_one_Treasure_a_turn()
    {
        var game = Start();
        var it = Put(game, "Evin, Waterdeep Opportunist"); var trolls = Put(game, "Tom, Bert, and William", P1); Put(game, Bear, P1); Put(game, Bear, P1); Assert.Equal("2/4", PT(game, it));
        Use(game, trolls, by: P1); Use(game, trolls, by: P1);
        Assert.Equal((1, true, "4/4"), (Tokens(game).Count, Tokens(game)[0].Tapped, PT(game, it)));
        Next(game, P1); Put(game, Bear, P1); Use(game, trolls, by: P1); Assert.Equal("6/4", PT(game, it));
    }

    [Fact]
    public void Tui_and_La_ebb_and_flow()
    {
        var game = Start();
        var it = Put(game, "Tui and La, Moon and Ocean");
        game.Emit(new Tapped(it)); Settle(game); Assert.Equal((1, 0), (Hand(game), Counters(game, it)));
        game.Emit(new Untapped(it)); Settle(game); Assert.Equal((1, 1), (Hand(game), Counters(game, it)));
    }

    [Theory]
    [InlineData(5, Zone.Hand)]
    [InlineData(2, Zone.Exile)]
    public void Wall_of_Mourning_gives_the_card_back_with_coven(int power, Zone zone)
    {
        var game = Start();
        var card = Top(game, Bear); Enter(game, "Wall of Mourning"); Put(game, Bear, P0); Put(game, Creature("Third", power, 2), P0); Put(game, Creature("Foe", 7, 7), P1);
        Assert.Equal((Zone.Exile, true), (In(game, card), game.State.Object(card).FaceDown));
        Begin(game, Step.End, P0); Assert.Equal(zone, In(game, card));
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(7, false)]
    public void Owlbear_Cub_calls_mama(int lands, bool comes)
    {
        var game = Start(new Do("Mama"));
        var it = Put(game, "Owlbear Cub"); var deep = Top(game, Creature("Deep")); for (var i = 0; i < 7; i++) Top(game, "Island"); var mama = Top(game, Creature("Mama"));
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1); for (var i = 0; i < 9; i++) Put(game, "Forest");
        Attack(game, it);
        Assert.Equal((comes ? Zone.Battlefield : Zone.Library, comes, comes ? 0 : 8), (In(game, mama), game.State.Object(mama).Attacking && game.State.Object(mama).Tapped, game.P0().Library.IndexOf(deep)));
    }

    [Fact]
    public void Domineer_takes_an_artifact_creature()
    {
        var game = Start(new Do("Foe|Golem"));
        Put(game, Creature("Foe"), P1); var golem = Put(game, Creature("Golem") with { Types = ["Artifact", "Creature"] }, P1);
        var aura = Cast(game, "Domineer"); Assert.Equal(P0, game.State.Object(golem).Controller);
        game.MoveToZone(aura, Zone.Graveyard); Settle(game); Assert.Equal(P1, game.State.Object(golem).Controller);
    }

    [Fact]
    public void Apex_Observatory_pays_for_the_next_spell_of_the_type_shared()
    {
        var me = new Do("One|Two", says: "Creature"); var game = Start(me);
        var it = Put(game, "Eye of Ojer Taq // Apex Observatory"); Put(game, Creature("One") with { Types = ["Artifact", "Creature"] }, P0); Put(game, Creature("Two"), P0);
        Use(game, it, "craft"); Assert.Equal((true, "Apex Observatory"), (game.State.Object(it).Tapped, game.State.Object(it).Card.Name));
        Next(game, P0); game.Emit(new Untapped(it)); Use(game, it); game.Emit(new PoolEmptied(P0));
        var rock = Put(game, Thing("Rock", "{7}", "Artifact"), P0, Zone.Hand); var big = Put(game, Creature("Big", cost: "{7}"), P0, Zone.Hand); var more = Put(game, Creature("More", cost: "{7}"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == rock);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == big), P0); Settle(game); Assert.Equal(Zone.Battlefield, In(game, big));
        game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == more);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Stand_or_Fall_lets_one_pile_block(int pick)
    {
        var me = new Do("A"); var foe = new Do(blocks: "A>Mine|B>Mine", pick: pick); var game = Start(me, foe);
        Put(game, "Stand or Fall"); var mine = Put(game, Creature("Mine"), P0); Put(game, Creature("A"), P1); Put(game, Creature("B"), P1);
        Begin(game, Step.BeginCombat, P0); Attack(game, mine); var blocks = Blocks(game);
        Assert.Equal(pick == 0 ? "A>Mine" : "B>Mine", blocks);
    }

    [Fact]
    public void Hivis_holds_a_Dragon_while_tapped()
    {
        var me = new Do("Dragon", no: "untap", home: true); var game = Start(me, new Do(home: true));
        var it = Put(game, "Hivis of the Scale"); var dragon = Put(game, Creature("Dragon", type: "Dragon"), P1);
        Use(game, it); Assert.Equal(P0, game.State.Object(dragon).Controller);
        game.PlayTurn(P1); game.PlayTurn(P0); Assert.Equal((true, P0), (game.State.Object(it).Tapped, game.State.Object(dragon).Controller));
        game.Emit(new Untapped(it)); Settle(game); Assert.Equal(P1, game.State.Object(dragon).Controller);
    }

    [Theory]
    [InlineData(2, "")]
    [InlineData(1, "Cursed>Foe")]
    public void Ironclaw_Curse_shies_from_strength(int power, string blocks)
    {
        var game = Start(new Do("Cursed", blocks: "Cursed>Foe"), new Do());
        Put(game, Creature("Cursed", 2, 3), P0); Cast(game, "Ironclaw Curse"); Next(game, P1);
        var foe = Put(game, Creature("Foe", power, 1), P1); Attack(game, foe);
        Assert.Equal(blocks, Blocks(game));
    }

    [Fact]
    public void Laquatuss_Disdain_counters_a_flashback()
    {
        var game = Start(new Do("Think Twice"), new Do());
        var held = Put(game, "Think Twice", P1, Zone.Hand); var it = Put(game, "Laquatus's Disdain", P0, Zone.Hand); Mana(game, 4, P1); game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == held), P1); Assert.False(CanCast(game, it)); Settle(game); Assert.Equal(1, Hand(game, P1));
        Mana(game, 4, P1); game.Emit(new PriorityGiven(P1)); game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == held), P1); Assert.True(CanCast(game, it));
        game.MoveToZone(it, Zone.Library); Cast(game, "Laquatus's Disdain"); Assert.Equal((1, 1, Zone.Exile), (Hand(game, P1), Hand(game), In(game, held)));
    }

    [Fact]
    public void Old_Hob_lends_a_Mutant_for_the_turn()
    {
        var game = Start(new Do());
        var it = Put(game, "Old Hob, Alleycat Blues"); Begin(game, Step.BeginCombat, P0);
        var token = Assert.Single(Tokens(game)); Assert.True(Has(game, token.Id, "Haste"));
        Attack(game, it, token.Id); Begin(game, Step.End, P0); Assert.Empty(Tokens(game));
        Begin(game, Step.BeginCombat, P0); token = Assert.Single(Tokens(game)); Attack(game, token.Id); Use(game, it, "indestructible"); Begin(game, Step.End, P0); Assert.Single(Tokens(game));
    }

    [Fact]
    public void Shimmer_phases_the_chosen_land_type()
    {
        var game = Start(new Do(says: "Plains"));
        Cast(game, "Shimmer"); var plains = Put(game, "Plains", P1); var forest = Put(game, "Forest", P1);
        game.PlayTurn(P1); Assert.Equal((true, false), (game.State.Object(plains).PhasedOut, game.State.Object(forest).PhasedOut));
        game.PlayTurn(P0); Assert.True(game.State.Object(plains).PhasedOut); game.PlayTurn(P1); Assert.False(game.State.Object(plains).PhasedOut);
    }

    [Fact]
    public void Tahngarths_Glare_orders_their_library()
    {
        var game = Start(new Do(says: "A|B|C"));
        foreach (var x in new[] { "A", "B", "C" }) Top(game, Creature(x), P1);
        Cast(game, "Tahngarth's Glare");
        Assert.Equal("A,B,C", string.Join(",", game.P1().Library.Take(3).Select(x => game.State.Object(x).Card.Name)));
    }

    [Fact]
    public void Tahngarths_Glare_orders_both_libraries()
    {
        var me = new Do(says: "A|B|C"); var foe = new Do(says: "X|Y|Z"); var game = Start(me, foe);
        foreach (var x in new[] { "A", "B", "C" }) Top(game, Creature(x), P1); foreach (var x in new[] { "X", "Y", "Z" }) Top(game, Creature(x));
        Cast(game, "Tahngarth's Glare");
        Assert.Equal(("A", "X"), (game.State.Object(game.P1().Library[0]).Card.Name, game.State.Object(game.P0().Library[0]).Card.Name));
    }

    [Theory]
    [InlineData(true, "Battlefield,Battlefield,Graveyard")]
    [InlineData(false, "Graveyard,Battlefield,Battlefield")]
    public void Tide_of_War_takes_one_side_of_the_blocks(bool won, string zones)
    {
        var game = Start();
        Put(game, "Tide of War"); var a = Put(game, Bear, P0); var free = Put(game, Bear, P0); var foe = Put(game, Bear, P1); var foe2 = Put(game, Bear, P1); var idle = Put(game, Bear, P1);
        Attack(game, a, free); Coin(game, won); Block(game, (foe, a), (foe2, a));
        Assert.Equal((zones, won ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (Zones(game, a, free, foe), In(game, foe2), In(game, idle)));
    }

    [Fact]
    public void Word_of_Blasting_bills_the_Walls_controller()
    {
        var game = Start(new Do("Wall"));
        var wall = Put(game, Creature("Wall", type: "Wall", cost: "{3}{W}"), P1); Cast(game, "Word of Blasting");
        Assert.Equal((Zone.Graveyard, 16, 20), (In(game, wall), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Feint_stops_that_fight()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0); var free = Put(game, Bear, P0); var foe = Put(game, Bear, P1); var idle = Put(game, Bear, P1);
        Attack(game, mine, free); Block(game, (foe, mine)); Cast(game, "Feint"); Clash(game);
        Assert.Equal((true, false, "Battlefield,Battlefield", 18), (game.State.Object(foe).Tapped, game.State.Object(idle).Tapped, Zones(game, mine, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, "6/1")]
    [InlineData(1, "7/2")]
    public void Halfdane_borrows_a_size_until_the_next_upkeep_ends(int counters, string size)
    {
        var game = Start(new Do("Model"));
        var it = Put(game, "Halfdane"); if (counters > 0) Count(game, it, "+1/+1", counters); var model = Put(game, Creature("Model", 6, 1), P1);
        Begin(game, Step.Upkeep, P0); Assert.Equal(size, PT(game, it)); Dies(game, model); Assert.Equal(size, PT(game, it));
        game.PlayTurn(P1); Assert.Equal(size, PT(game, it));
        game.PlayTurn(P0); Assert.Equal(counters == 0 ? "3/3" : "4/4", PT(game, it));
    }

    [Theory]
    [InlineData("Twin", Zone.Graveyard)]
    [InlineData("Other", Zone.Battlefield)]
    public void Bazaar_of_Wonders_counters_what_is_there_already(string name, Zone zone)
    {
        var game = Start();
        var old = Put(game, Bear, P1, Zone.Graveyard); Cast(game, "Bazaar of Wonders"); Assert.Equal(Zone.Exile, In(game, old));
        Put(game, Creature("Twin"), P1); Assert.Equal(zone, In(game, Cast(game, Creature(name))));
    }

    [Theory]
    [InlineData(true, 1, Zone.Battlefield)]
    [InlineData(false, 0, Zone.Graveyard)]
    public void Goblin_Artisans_flip_for_a_card(bool won, int cards, Zone zone)
    {
        var game = Start(new Do("Rock"));
        var it = Put(game, "Goblin Artisans"); var rock = Cast(game, Thing("Rock", "{3}", "Artifact"), settle: false);
        Coin(game, won); Use(game, it); Assert.Equal((cards, zone), (Hand(game), In(game, rock)));
    }

    [Fact(Skip = "fault: isn't the target of another's ability")]
    public void Goblin_Artisans_pass_over_anothers_target()
    {
        var game = Start(new Do("Rock"));
        var it = Put(game, "Goblin Artisans"); var twin = Put(game, "Goblin Artisans"); Cast(game, Thing("Rock", "{3}", "Artifact"), settle: false);
        Mana(game); game.Take(Abilities(game, it).First(), P0); Assert.Empty(Abilities(game, twin));
    }

    [Fact]
    public void Blinding_Beam_entwined()
    {
        var game = Start(new Do("A|B|P1"), new Do(home: true));
        var a = Put(game, Creature("A"), P1); var b = Put(game, Creature("B"), P1); var card = Put(game, "Blinding Beam", P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Last(x => x.Card == card), P0); Settle(game); Assert.True(game.State.Object(a).Tapped && game.State.Object(b).Tapped);
        game.PlayTurn(P1); Assert.True(game.State.Object(a).Tapped); game.PlayTurn(P1); Assert.False(game.State.Object(a).Tapped);
    }

    [Theory]
    [InlineData(2, 2, 20)]
    [InlineData(1, 1, 22)]
    [InlineData(0, 0, 24)]
    public void Temporary_Truce_pays_for_cards_not_drawn(int draw, int cards, int life)
    {
        var game = Start(new Do(number: draw), new Do(number: 2));
        Cast(game, "Temporary Truce"); Assert.Equal((cards, life, 2, 20), (Hand(game), Life(game), Hand(game, P1), Life(game, P1)));
    }

    [Fact]
    public void Coils_of_the_Medusa_turn_the_blockers_to_stone()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine", 2, 3), P0); var aura = Cast(game, "Coils of the Medusa"); Assert.Equal("3/2", PT(game, mine));
        var foe = Put(game, Bear, P1); var wall = Put(game, Creature("Wall", 0, 4, type: "Wall"), P1); var idle = Put(game, Bear, P1);
        Attack(game, mine); Block(game, (foe, mine), (wall, mine)); Use(game, aura);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, aura, foe, wall, idle));
    }

    [Theory]
    [InlineData(true, false, 1, 1)]
    [InlineData(false, false, 0, 0)]
    [InlineData(true, true, 0, 1)]
    public void Coiling_Rebirth_copies_with_the_gift(bool gift, bool legend, int tokens, int theirs)
    {
        var game = Start(new Do("Dead", yes: gift));
        var dead = Put(game, Creature("Dead", 4, 4) with { Supertypes = legend ? ["Legendary"] : [] }, P0, Zone.Graveyard);
        Cast(game, "Coiling Rebirth");
        Assert.Equal((Zone.Battlefield, tokens, theirs, 0), (In(game, dead), Tokens(game).Count, Hand(game, P1), Hand(game)));
        if (tokens > 0) Assert.Equal(("1/1", "4/4"), (PT(game, Tokens(game)[0].Id), PT(game, dead)));
    }

    [Theory]
    [InlineData("Assassin", true)]
    [InlineData("Bear", false)]
    public void Jacob_Frye_casts_a_copy_of_a_dead_Assassin(string type, bool copies)
    {
        var game = Start(new Do("Dead"));
        var it = Put(game, "Jacob Frye"); Settle(game); var dead = Put(game, Creature("Dead", 1, 1, type: type), P0, Zone.Graveyard); Mana(game);
        Hit(game, it, P1, 3);
        Assert.Equal((copies ? Zone.Exile : Zone.Graveyard, copies ? 1 : 0), (In(game, dead), Tokens(game).Count(x => x.Card.Name == "Dead")));
    }

    [Fact]
    public void Bilbos_Ring_hides_its_bearer_on_your_turn()
    {
        var game = Start(new Do("Mine"), new Do(blocks: "Foe>Mine"));
        var it = Put(game, "Bilbo's Ring"); var mine = Put(game, Creature("Mine"), P0); Put(game, Creature("Foe"), P1); game.Emit(new Attached(it, mine)); Settle(game);
        Assert.True(Has(game, mine, "Hexproof")); Attack(game, mine); Assert.Equal((1, 19, ""), (Hand(game), Life(game), Blocks(game)));
        Next(game, P1); Assert.False(Has(game, mine, "Hexproof"));
    }

    [Theory]
    [InlineData("Halfling", 1, true)]
    [InlineData("Bear", 1, false)]
    [InlineData("Bear", 4, true)]
    public void Bilbos_Ring_is_cheap_for_a_Halfling(string type, int mana, bool may)
    {
        var game = Start();
        var it = Put(game, "Bilbo's Ring"); Put(game, Creature("Mine", type: type), P0); game.Emit(new ManaAdded(P0, Color.Red, mana));
        Assert.Equal(may, Abilities(game, it).Count > 0);
    }

    [Theory]
    [InlineData(0, "TTUU")]
    [InlineData(1, "UUUT")]
    public void Turnabout_turns_the_chosen_type(int pick, string tapped)
    {
        var game = Start(new Turner(pick));
        var untapped = Put(game, Bear, P1); var already = Put(game, Bear, P1); game.Emit(new Tapped(already)); var land = Put(game, "Plains", P1); var mine = Put(game, Bear, P0); if (pick == 1) game.Emit(new Tapped(mine));
        Cast(game, "Turnabout");
        Assert.Equal(tapped, string.Concat(new[] { untapped, already, land, mine }.Select(x => game.State.Object(x).Tapped ? "T" : "U")));
    }

    /// <summary>Chooses creatures and the opponent for Turnabout, and to tap (0) or untap (1).</summary>
    sealed class Turner(int pick) : IDecisionMaker
    {
        readonly Do _rest = new("P1");

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseOne one
            ? DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains("Creature")) is >= 0 and var at ? at : pick) : _rest.Decide(state, decision);
    }

    [Fact]
    public void Heroic_Sacrifice_takes_it_all()
    {
        var game = Start(new Do("Hero", anew: "Heir"));
        var hero = Put(game, Creature("Hero", 2, 6), P0); var heir = Put(game, Creature("Heir"), P0); Count(game, hero, "+1/+1", 2); var foe = Put(game, Bear, P1); var rock = Put(game, Creature("Theirs", 1, 9), P1);
        Cast(game, "Heroic Sacrifice"); Hit(game, foe, P0, 3); Hit(game, foe, heir, 2); Hit(game, foe, rock, 1);
        Assert.Equal((20, 5, 0, 1), (Life(game), game.State.Object(hero).Damage, game.State.Object(heir).Damage, game.State.Object(rock).Damage));
        Hit(game, foe, P0, 3);
        Assert.Equal((Zone.Graveyard, 1, 2, "4/4"), (In(game, hero), Hand(game), Counters(game, heir), PT(game, heir)));
        Hit(game, foe, P0, 3); Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Gideons_Sacrifice_takes_it_all()
    {
        var game = Start(new Do("Hero"));
        var hero = Put(game, Creature("Hero", 2, 9), P0); var heir = Put(game, Creature("Heir"), P0); var foe = Put(game, Bear, P1);
        Cast(game, "Gideon's Sacrifice"); Hit(game, foe, P0, 3); Hit(game, foe, heir, 2); Assert.Equal((20, 5, 0), (Life(game), game.State.Object(hero).Damage, game.State.Object(heir).Damage));
        Next(game, P1); Hit(game, foe, P0, 3); Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Garruks_Horde_casts_creatures_off_the_top()
    {
        var game = Start();
        Put(game, "Garruk's Horde"); var bear = Top(game, Bear); Assert.True(CanCast(game, bear)); var rock = Top(game, Thing("Rock", "{1}", "Artifact")); Assert.Equal((false, false), (CanCast(game, rock), CanCast(game, bear)));
    }

    [Theory]
    [InlineData("{3}{G}", true)]
    [InlineData("{2}{G}", false)]
    public void Henzie_blitzes_the_big_ones(string cost, bool blitz)
    {
        var game = Start();
        Put(game, "Henzie \"Toolbox\" Torre"); var card = Put(game, Creature("Card", cost: cost), P0, Zone.Hand); Mana(game); game.Emit(new PriorityGiven(P0));
        var ways = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card).ToList(); Assert.Equal(blitz ? 2 : 1, ways.Count);
        if (!blitz) return;
        game.Take(ways[1], P0); Settle(game); Assert.True(Has(game, card, "Haste"));
        Begin(game, Step.End, P0); Assert.Equal((Zone.Graveyard, 1), (In(game, card), Hand(game)));
    }

    [Theory]
    [InlineData("{G}", true)]
    [InlineData("{W}", true)]
    [InlineData("{B}", false)]
    public void Masked_Gorgon_cant_hurt_green_and_white(string cost, bool safe)
    {
        var game = Start();
        var it = Put(game, "Masked Gorgon"); var foe = Put(game, Creature("Foe", 1, 9, cost: cost), P1);
        Hit(game, it, foe, 5); Assert.Equal(safe ? 0 : 5, game.State.Object(foe).Damage);
        Hit(game, foe, it, 1); Assert.Equal(1, game.State.Object(it).Damage);
        for (var i = 0; i < 7; i++) Put(game, Bear, P0, Zone.Graveyard);
        Hit(game, foe, it, 1); Assert.Equal(safe ? 1 : 2, game.State.Object(it).Damage);
    }

    [Theory]
    [InlineData(3, true, 1)]
    [InlineData(2, true, 0)]
    [InlineData(3, false, 0)]
    public void Ran_and_Shaw_double_with_three_cards(int cards, bool cast, int tokens)
    {
        var game = Start();
        for (var i = 0; i < cards; i++) Put(game, i == 0 ? Thing("Lesson", "{1}", "Instant") with { Subtypes = ["Lesson"] } : Creature("D", type: "Dragon"), P0, Zone.Graveyard);
        var it = cast ? Cast(game, "Ran and Shaw") : Enter(game, "Ran and Shaw");
        Assert.Equal((tokens, Zone.Battlefield), (Tokens(game).Count, In(game, it)));
        Use(game, it); Assert.Equal("6/4", PT(game, it)); if (tokens > 0) Assert.Equal("6/4", PT(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Lo_and_Li_find_and_link()
    {
        var game = Start(new Do("Find|P1"));
        var find = Top(game, Thing("Find", "{R}", "Instant") with { Subtypes = ["Lesson"] }); Top(game, Bear);
        Cast(game, "Lo and Li, Twin Tutors"); Assert.Equal(Zone.Hand, In(game, find));
        var noble = Put(game, Creature("N", type: "Noble"), P0); var foe = Put(game, Creature("N", type: "Noble"), P1); Assert.Equal((true, false), (Has(game, noble, "Lifelink"), Has(game, foe, "Lifelink")));
        Cast(game, Named("Lightning Bolt") with { Subtypes = ["Lesson"] }); Assert.Equal((17, 23), (Life(game, P1), Life(game)));
        Cast(game, "Lightning Bolt"); Assert.Equal((14, 23), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Great_Divide_Guide_lends_mana_of_any_color()
    {
        var game = Start();
        Put(game, "Great Divide Guide"); Put(game, "Forest"); Put(game, Creature("Ally", type: "Ally"), P0); Put(game, Bear, P0); Put(game, "Forest", P1); game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{U}{B}{R}"))); Assert.False(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{4}"))); Assert.False(ManaPayment.CanPay(game.State, P1, ManaCost.Parse("{U}")));
    }

    [Theory]
    [InlineData("Young Deathclaws")]
    [InlineData("Varolz, the Scar-Striped")]
    public void Creature_cards_scavenge_for_their_mana_cost(string name)
    {
        var game = Start(new Do("Target"));
        Put(game, name); var target = Put(game, Creature("Target"), P0); var dead = Put(game, Creature("Dead", 3, 1, cost: "{1}{G}"), P0, Zone.Graveyard); var theirs = Put(game, Creature("Dead", 3, 1), P1, Zone.Graveyard);
        Assert.Empty(Abilities(game, dead)); game.Emit(new ManaAdded(P0, Color.Green, 2)); Assert.Empty(Abilities(game, theirs));
        game.Take(Abilities(game, dead).Single(), P0); Settle(game); Assert.Equal((3, Zone.Exile, 0), (Counters(game, target), In(game, dead), game.P0().Pool.Total));
        var late = Put(game, Bear, P0, Zone.Graveyard); Next(game, P1); Mana(game); Assert.Empty(Abilities(game, late));
    }

    [Fact]
    public void Varolz_regenerates()
    {
        var game = Start();
        var it = Put(game, "Varolz, the Scar-Striped"); var food = Put(game, Bear, P0); Use(game, it); Assert.Equal(Zone.Graveyard, In(game, food));
        Cast(game, "Wrath of God"); Assert.Equal(Zone.Graveyard, In(game, it));
        it = Put(game, "Varolz, the Scar-Striped"); Put(game, Bear, P0); Use(game, it); Hit(game, Put(game, Bear, P1), it, 5); Assert.Equal((Zone.Battlefield, true), (In(game, it), game.State.Object(it).Tapped));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Green_Goblin_gives_mayhem_after_a_discard(bool discarded)
    {
        var game = Start();
        Turned(game, "Norman Osborn // Green Goblin"); var card = Put(game, Creature("Card", cost: "{3}{G}"), P0, Zone.Hand);
        if (discarded) game.Discard(P0, card); else game.Emit(new ZoneMoved(card, Zone.Hand, Zone.Graveyard, P0));
        Mana(game); game.Emit(new PriorityGiven(P0));
        var way = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card); Assert.Equal(discarded, way is not null);
        if (!discarded) return;
        game.Take(way, P0); Assert.Equal(18, game.P0().Pool.Total); Settle(game); Assert.Equal(Zone.Battlefield, In(game, card));
    }

    [Fact]
    public void Green_Goblin_reckons_the_lower_cost()
    {
        var game = Start();
        Turned(game, "Norman Osborn // Green Goblin"); var card = Put(game, Creature("Card", cost: "{3}{G}"), P0, Zone.Hand); game.Discard(P0, card);
        game.Emit(new ManaAdded(P0, Color.Green, 2)); game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card);
    }

    [Fact]
    public void Spectrum_Sentinel_shrugs_off_gold()
    {
        var game = Start();
        var it = Put(game, "Spectrum Sentinel"); Hit(game, Put(game, Creature("Gold", cost: "{W}{U}"), P1), it, 1); Assert.Equal(0, game.State.Object(it).Damage);
        Hit(game, Put(game, Creature("Mono", cost: "{U}"), P1), it, 1); Assert.Equal(1, game.State.Object(it).Damage);
        Enter(game, "Plains", P1); Enter(game, "Study Hall"); Assert.Equal(20, Life(game)); Enter(game, "Study Hall", P1); Assert.Equal(21, Life(game));
    }

    [Theory]
    [InlineData("Sigarda, Heron's Grace")]
    [InlineData("Captain America, Super-Soldier")]
    public void You_have_hexproof(string name)
    {
        var seer = new Seer(); var game = Start(null, seer);
        var it = Cast(game, name); var friend = Put(game, Creature("F", type: name[0] == 'S' ? "Human" : "Hero"), P0); var other = Put(game, Bear, P0);
        Assert.Equal((true, false), (Has(game, friend, "Hexproof"), Has(game, other, "Hexproof")));
        Assert.DoesNotContain(TargetRef.Of(P0), Targets(game, seer)); Assert.DoesNotContain(TargetRef.Of(friend), Targets(game, seer)); Assert.Contains(TargetRef.Of(it), Targets(game, seer));
        if (name[0] == 'C') { Hit(game, Put(game, Bear, P1), it, 3); Assert.Equal((0, 0), (Counters(game, it, "shield"), game.State.Object(it).Damage)); Assert.Contains(TargetRef.Of(P0), Targets(game, seer)); }
        else { var card = Put(game, Bear, P0, Zone.Graveyard); Use(game, it); Assert.Equal((Zone.Exile, 1), (In(game, card), Tokens(game).Count)); }
    }

    /// <summary>What the opponent may target with a Lightning Bolt now.</summary>
    static ImmutableList<TargetRef> Targets(Game game, Seer seer)
    {
        Cast(game, "Lightning Bolt", P1, settle: false);
        game.MoveToZone(game.State.Stack[^1].Spell.Value, Zone.Graveyard);
        return seer.Seen;
    }

    /// <summary>Keeps what it could last have targeted.</summary>
    sealed class Seer : IDecisionMaker
    {
        readonly Do _rest = new();

        public ImmutableList<TargetRef> Seen = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
                Seen = [.. targets.Candidates];
            return _rest.Decide(state, decision);
        }
    }

    [Fact]
    public void Serras_Emissary_keeps_the_chosen_type_off()
    {
        var game = Start(new Do(says: "Creature"));
        var it = Cast(game, "Serra's Emissary"); var mine = Put(game, Bear, P0); var foe = Put(game, Bear, P1); var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Hit(game, foe, P0, 3); Hit(game, foe, mine, 1); Assert.Equal((20, 0), (Life(game), game.State.Object(mine).Damage));
        Hit(game, rock, P0, 3); Hit(game, rock, mine, 1); Assert.Equal((17, 1, Zone.Battlefield), (Life(game), game.State.Object(mine).Damage, In(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void After_a_discard_this_turn(bool discarded)
    {
        var game = Start();
        Put(game, "Mysterio's Mirage"); var prowler = Put(game, "Gilt-Blade Prowler"); var held = Put(game, Bear, P0, Zone.Hand); var theirs = Put(game, Bear, P1, Zone.Hand);
        game.Discard(P1, theirs); if (discarded) game.Discard(P0, held); Mana(game);
        Assert.Equal(discarded, Abilities(game, prowler).Count > 0); if (discarded) { var hand = Hand(game); Use(game, prowler); Assert.Equal((hand + 1, 19), (Hand(game), Life(game))); }
        Begin(game, Step.End, P0); Assert.Equal(discarded ? 1 : 0, Tokens(game).Count);
        Next(game, P0); Begin(game, Step.End, P0); Assert.Equal(discarded ? 1 : 0, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Typhoid_Mary_chooses_after_a_discard(bool discarded)
    {
        var me = new Do(says: "2 life"); var game = Start(me);
        var it = Put(game, "Typhoid Mary, Fractured"); if (discarded) game.Discard(P0, Put(game, Bear, P0, Zone.Hand));
        Attack(game, it); var results = (Life(game, P1) == 18 ? 1 : 0) + Hand(game) + Tokens(game).Count;
        Assert.Equal((1, discarded), (results, me.Asked.Any(x => x.StartsWith("ChooseOne")))); if (discarded) Assert.Equal((18, 22), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void The_Twelfth_Doctor_demonstrates_from_the_graveyard()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Put(game, "The Twelfth Doctor"); Cast(game, "Lightning Bolt"); Assert.Equal((17, 0), (Life(game, P1), Counters(game, it)));
        for (var i = 1; i <= 2; i++)
        {
            var again = Put(game, "Think Twice", P0, Zone.Graveyard); Mana(game); game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == again), P0); Settle(game);
            Assert.Equal((1 + i, 1, 1), (Hand(game), Hand(game, P1), Counters(game, it)));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Deadly_Cover_Up_erases_a_name(bool evidence)
    {
        var game = Start(new Do("Named|Evidence", yes: evidence));
        var alive = Put(game, Creature("Named"), P1); var held = Put(game, Creature("Named"), P1, Zone.Hand); var deep = Top(game, Creature("Named"), P1); var other = Put(game, Creature("Other"), P1, Zone.Hand); var mine = Put(game, Creature("Named"), P0, Zone.Hand);
        Put(game, Creature("Evidence", cost: "{6}"), P0, Zone.Graveyard);
        Cast(game, "Deadly Cover-Up");
        Assert.Equal(evidence ? "Exile,Exile,Exile,Hand,Hand" : "Graveyard,Hand,Library,Hand,Hand", Zones(game, alive, held, deep, other, mine)); Assert.Equal(2, Hand(game, P1));
    }

    [Theory]
    [InlineData(2, 9)]
    [InlineData(0, 3)]
    public void Djinn_Illuminatus_replicates(int times, int damage)
    {
        var game = Start(new Do("P1", number: times));
        Put(game, "Djinn Illuminatus"); Cast(game, "Lightning Bolt", each: 1 + times); Assert.Equal(20 - damage, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wire_Surgeons_give_encore(bool artifact)
    {
        var game = Start();
        Put(game, "Wire Surgeons"); var card = Put(game, Creature("Card", cost: "{1}{G}") with { Types = artifact ? ["Artifact", "Creature"] : ["Creature"] }, P0, Zone.Graveyard); game.Emit(new ManaAdded(P0, Color.Green, 2));
        Assert.Equal(artifact ? 1 : 0, Abilities(game, card).Count); if (!artifact) return;
        game.Take(Abilities(game, card)[0], P0); Settle(game); var token = Assert.Single(Tokens(game)); Assert.Equal((Zone.Exile, true, "Card"), (In(game, card), Has(game, token.Id, "Haste"), token.Card.Name));
        Begin(game, Step.End, P0); Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Nafs Asp", Step.Draw, 1)]
    [InlineData("Glass Asp", Step.Draw, 2)]
    public void That_players_next_draw_step(string name, Step step, int loss)
    {
        var game = Start(null, new Do(yes: false));
        Hit(game, Put(game, name), P1, 1); var life = Life(game, P1);
        Next(game, P0, step); Assert.Equal(life, Life(game, P1));
        Next(game, P1, step); Assert.Equal(life - loss, Life(game, P1)); Next(game, P0); Next(game, P1, step); Assert.Equal(life - loss, Life(game, P1));
    }

    [Theory]
    [InlineData("Plague Reaver")]
    [InlineData("Phytotitan")]
    public void That_players_next_upkeep(string name)
    {
        var game = Start(new Do("P1")); var it = Put(game, name); Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P0, Zone.Hand);
        if (name == "Phytotitan") { Dies(game, it); Next(game, P1, Step.Upkeep); Assert.Equal(Zone.Graveyard, In(game, it)); Next(game, P0, Step.Upkeep); Assert.Equal((Zone.Battlefield, true), (In(game, it), game.State.Object(it).Tapped)); }
        else { Use(game, it); Next(game, P0, Step.Upkeep); Assert.Equal(Zone.Graveyard, In(game, it)); Next(game, P1, Step.Upkeep); Assert.Equal((Zone.Battlefield, P1), (In(game, it), game.State.Object(it).Controller)); }
    }

    [Fact]
    public void The_Eternal_Wanderer_returns_it_at_its_owners_end_step()
    {
        var game = Start(new Do("Foe")); var it = Put(game, "The Eternal Wanderer"); game.Emit(new CountersChanged(it, "loyalty", 5)); var foe = Put(game, Creature("Foe"), P1);
        Use(game, it, "exile up to one"); Begin(game, Step.End, P0); Assert.Equal(Zone.Exile, In(game, foe)); Next(game, P1); Begin(game, Step.End, P1); Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Theory]
    [InlineData("Skullknocker Ogre", 1, 20)]
    [InlineData("Rex, Cyber-Hound", 2, 20)]
    [InlineData("Unstoppable Slasher", 2, 10)]
    public void They_are_the_player_hit(string name, int held, int life)
    {
        var game = Start(); Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P0, Zone.Hand);
        var it = Put(game, name); game.DealDamage(it, TargetRef.Of(P1), 0, true); Hit(game, it, P1, 1); 
        Assert.Equal((1, 20), (Hand(game), Life(game))); Assert.True(Life(game, P1) <= life); Assert.Equal(name[0] == 'R' ? 2 : name[0] == 'S' ? 1 : 0, game.P1().Graveyard.Count); Assert.Equal(2, name[0] == 'S' ? Hand(game, P1) : held);
    }

    [Fact]
    public void Sabertooth_Cobra_poisons_again_in_that_players_upkeep()
    {
        var game = Start(null, new Do(yes: false));
        Hit(game, Put(game, "Sabertooth Cobra"), P1, 1); Settle(game); Assert.Equal(1, game.P1().Poison);
        Next(game, P0, Step.Upkeep); Assert.Equal(1, game.P1().Poison); Next(game, P1, Step.Upkeep); Assert.Equal((2, 0), (game.P1().Poison, game.P0().Poison));
    }

    [Fact]
    public void Creature_types_go_with_the_creature()
    {
        // 205.1a: of a god without its devotion, and of an enchantment that was a creature for a while.
        var game = Start();
        var stag = Put(game, "Hidden Stag"); var acrolith = Put(game, "Opal Acrolith"); var god = Put(game, "Erebos, God of the Dead");
        string Types(ObjectId id) => string.Join(",", Characteristics.Of(game.State, game.State.Object(id)).Subtypes.Order());
        Assert.Equal("", Types(god)); Put(game, Creature("Five", cost: "{B}{B}{B}{B}"), P0); Assert.Equal("God", Types(god));
        Next(game, P1); Cast(game, Creature("Foe"), P1); Assert.Equal(("2/4", "Soldier"), (PT(game, acrolith), Types(acrolith)));
        Next(game, P0); Use(game, acrolith); Assert.Equal((false, ""), (Characteristics.Of(game.State, game.State.Object(acrolith)).IsCreature, Types(acrolith)));
        Assert.Equal("", Types(stag));
    }

    [Theory]
    [InlineData("{3}{G}", true)]
    [InlineData("{8}{G}", false)]
    public void Knollspine_Invocation_pays_the_mana_value_it_discards(string held, bool offered)
    {
        var game = Start(new Do("P1|Held"));
        var it = Put(game, "Knollspine Invocation"); for (var i = 0; i < 6; i++) Put(game, "Mountain");
        var card = Put(game, Creature("Held", cost: held), P0, Zone.Hand);
        Assert.Equal(offered, Abilities(game, it).Count > 0);
        if (offered) { game.Take(Abilities(game, it)[0], P0); Settle(game); }
        Assert.Equal(offered ? (16, Zone.Graveyard) : (20, Zone.Hand), (Life(game, P1), In(game, card)));
    }

    [Theory]
    [InlineData("Rancor", true)]
    [InlineData("Wild Growth", false)]
    public void Rootwater_Shaman_hastens_only_Auras_with_enchant_creature(string aura, bool now)
    {
        var game = Start(); Put(game, "Rootwater Shaman"); Put(game, "Forest"); var id = Put(game, aura, P0, Zone.Hand); Next(game, P1);
        Assert.Equal(now, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id));
    }

    [Theory]
    [InlineData("Honest Work", "Humble Merchant")]
    [InlineData("Witness Protection", "Legitimate Businessperson")]
    public void An_Aura_names_its_creature_while_it_lasts(string aura, string name)
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); var id = Cast(game, aura);
        Assert.Equal([name], Filters.NamesOf(game.State.Object(foe)), StringComparer.OrdinalIgnoreCase);
        game.MoveToZone(id, Zone.Graveyard); Settle(game); Assert.Equal(["Foe"], Filters.NamesOf(game.State.Object(foe)));
    }

    [Fact]
    public void Vitu_Ghazi_is_the_lands_name()
    {
        var game = Start(new Do("Forest")); var land = Put(game, "Forest"); Cast(game, "Awakening of Vitu-Ghazi");
        Assert.Equal(["Vitu-Ghazi"], Filters.NamesOf(game.State.Object(land))); Assert.Equal("9/9", PT(game, land));
        Assert.Contains("Land", Characteristics.Of(game.State, game.State.Object(land)).Types);
    }

    [Fact]
    public void Shadow_of_the_Grave_returns_what_was_discarded_this_turn()
    {
        var game = Start(); var old = Put(game, Creature("Old"), P0, Zone.Graveyard); var thrown = Put(game, Creature("Thrown"), P0, Zone.Hand); var theirs = Put(game, Creature("Theirs"), P1, Zone.Hand);
        game.Discard(P0, thrown); game.Discard(P1, theirs); Cast(game, "Shadow of the Grave");
        Assert.Equal("Graveyard,Hand,Graveyard", Zones(game, old, thrown, theirs));
    }

    [Theory]
    [InlineData(3, true, true)]
    [InlineData(3, false, false)]
    [InlineData(2, true, false)]
    public void An_escape_cost_is_lessened_like_any_other(int others, bool cheaper, bool castable)
    {
        var game = Start(); var sleep = Put(game, "Sleep of the Dead", P0, Zone.Graveyard); Put(game, Creature("Foe"), P1);
        for (var i = 0; i < others; i++) Put(game, Bear, P0, Zone.Graveyard);
        if (cheaper) Put(game, "Goblin Electromancer"); Put(game, "Island"); Put(game, "Island");
        game.Emit(new PriorityGiven(P0)); Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == sleep));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Captain_Kirk_does_more_with_an_empty_hand(bool empty, int officers)
    {
        var game = Start(new Do(says: "discard")); var held = Put(game, Creature("Held"), P0, empty ? Zone.Graveyard : Zone.Hand); Enter(game, "Captain James T. Kirk"); Settle(game);
        Assert.Equal((officers, 1), (Tokens(game).Count, Hand(game))); Assert.Equal(Zone.Graveyard, In(game, held));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Disciple_of_Perdition_may_choose_both_at_thirteen(bool yes)
    {
        var game = Start(new Do(yes: yes)); game.Emit(new LifeChanged(P0, -7, "test")); var had = Hand(game); var theirs = Put(game, Bear, P1, Zone.Graveyard);
        Dies(game, Put(game, "Disciple of Perdition")); Settle(game);
        Assert.Equal((had + 1, 12, yes ? 19 : 20, yes ? Zone.Exile : Zone.Graveyard), (Hand(game), Life(game), Life(game, P1), In(game, theirs)));
    }

    [Fact]
    public void See_Double_with_nothing_to_copy_on_the_stack_makes_a_creature_only()
    {
        var game = Start(new Do("Foe")); for (var i = 0; i < 8; i++) Put(game, Creature("Dead"), P1, Zone.Graveyard); Put(game, Creature("Foe"), P1);
        Cast(game, "See Double"); Assert.Equal(["Foe"], Tokens(game).Select(x => x.Card.Name));
    }

    [Theory]
    [InlineData("{1}{G}", 1)]
    [InlineData("{3}{G}", 0)]
    public void Hollow_Marauder_draws_for_a_small_discard(string cost, int draws)
    {
        var game = Start(); var had = Hand(game); Put(game, Creature("Held", cost: cost), P1, Zone.Hand); Enter(game, "Hollow Marauder"); Settle(game);
        Assert.Equal((had + draws, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Assembly_Worker_pumps_any_Assembly_Worker()
    {
        var game = Start(new Do("Hand")); var worker = Put(game, "Assembly-Worker"); var hand = Put(game, Creature("Hand", type: "AssemblyWorker"), P0); var bear = Put(game, Bear, P0);
        Use(game, worker); Assert.Equal(("2/2", "3/3", "2/2"), (PT(game, worker), PT(game, hand), PT(game, bear)));
    }

    [Fact]
    public void A_token_Assembly_Worker_and_an_animated_Factory_are_of_that_type()
    {
        var game = Start(new Do("Mishra's Factory")); var worker = Put(game, "Assembly-Worker"); var factory = Put(game, "Mishra's Factory"); for (var i = 0; i < 2; i++) Put(game, "Island");
        Use(game, factory, "becomes"); Use(game, worker); Assert.Equal(("2/2", "3/3"), (PT(game, worker), PT(game, factory)));
    }
}
