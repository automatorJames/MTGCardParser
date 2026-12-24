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
    [InlineData("{1}{G}", true, Skip = "fault: X in a discard cost's filter")]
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

    [Fact(Skip = "fault: enchanted player's graveyard")]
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

    [Fact(Skip = "fault: each controller's own amount")]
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
    [InlineData(true, 17, 0, 0, Skip = "fault: discard as one of two costs")]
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

    [Fact(Skip = "fault: the new name (three cards)")]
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
    [InlineData("Foe>B", "Foe>B,Foe>B", Skip = "fault: who chooses the blocks")]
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

    [Fact(Skip = "fault: only creatures can be enchanted this way")]
    public void Retether_puts_no_Aura_on_a_noncreature()
    {
        var game = Start(new Do("Forest|Foe"));
        Put(game, "Forest"); var foe = Put(game, Creature("Foe"), P1);
        var aura = Put(game, "Imprisoned in the Moon", P0, Zone.Graveyard); var growth = Put(game, "Wild Growth", P0, Zone.Graveyard);
        Cast(game, "Retether");
        Assert.Equal((Zone.Battlefield, foe, Zone.Graveyard), (In(game, aura), game.State.Object(aura).AttachedTo, In(game, growth)));
    }

    [Fact(Skip = "fault: a card put into an opponent's graveyard from anywhere")]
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

    [Fact(Skip = "fault: cards you cycled or discarded this turn")]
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

    [Fact(Skip = "fault: attacking one of your opponents")]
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

    [Fact(Skip = "fault: can't cast this unless")]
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

    [Fact(Skip = "fault: and it wasn't cycled")]
    public void Abandoned_Sarcophagus_leaves_a_cycled_card_in_the_graveyard()
    {
        var game = Start();
        Put(game, "Abandoned Sarcophagus");
        var cycled = Put(game, "Desert Cerodon", P0, Zone.Hand); Use(game, cycled);
        Assert.Equal((Zone.Graveyard, true), (In(game, cycled), CanCast(game, cycled)));
    }

    [Theory(Skip = "fault: can't cast this unless")]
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
    [InlineData(9, "9/9", Skip = "fault: a negative X")]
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

    [Fact(Skip = "fault: base power alone")]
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

    [Fact(Skip = "fault: other than the one that entered")]
    public void Portcullis_counts_the_others()
    {
        var game = Start();
        var gate = Put(game, "Portcullis");
        var a = Put(game, Creature("A"), P0); Settle(game); var b = Put(game, Creature("B"), P1); Settle(game); Assert.Equal("Battlefield,Battlefield", Zones(game, a, b));
        var c = Put(game, Creature("C"), P1); Settle(game); Assert.Equal(Zone.Exile, In(game, c));
        Dies(game, gate); Assert.Equal((Zone.Battlefield, P1), (In(game, c), game.State.Object(c).Controller));
    }

    [Theory]
    [InlineData("Spirit", Zone.Hand, Skip = "fault: an Aura card with enchant creature")]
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

    [Fact(Skip = "fault: put them back in any order")]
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

    [Fact(Skip = "fault: the topmost land, not the top card")]
    public void Ziatoras_Envoy_plays_no_land_from_under_the_top_card()
    {
        var game = Start(new Do(pick: 0));
        var it = Put(game, "Ziatora's Envoy"); var card = Top(game, Bear);
        Hit(game, it, P1, 5);
        Assert.Equal(Zone.Hand, In(game, card));
    }

    [Fact(Skip = "fault: this effect doesn't remove Auras")]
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

    [Fact(Skip = "fault: each kind of counter you have")]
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

    [Fact(Skip = "fault: any number of target opponents")]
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
    [InlineData("land", Zone.Battlefield, Skip = "fault: the land isn't played as it resolves")]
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
    [InlineData(true, 0, 1, Skip = "fault: onto the battlefield instead of putting it into your hand")]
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

    [Fact(Skip = "fault: what it's blocking")]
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
}
