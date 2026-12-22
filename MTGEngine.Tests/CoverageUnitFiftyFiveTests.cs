using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 55: one of each chosen and the rest lost, colors spared, and dice at their highest.</summary>
public sealed class CoverageUnitFiftyFiveTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Takes the most of everything offered and says yes (or no), attacking with all it can.</summary>
    sealed class Eager(bool yes = true, int option = 0, bool face = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            // Theirs first, creatures before players.
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => face && x.IsPlayer && x.Player != targets.Player ? -1 : x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: yes),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            ChooseOne one => DecisionResponse.Choose(Math.Min(option, one.Options.Count - 1)),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
            _ => _rest.Decide(state, decision),
        };
    }

    /// <summary>Picks what has the name given whenever it can, and pays or not as told.</summary>
    sealed class Fed(string name, bool yes = true) : IDecisionMaker
    {
        readonly Eager _else = new(yes);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == name).ToList() is { Count: > 0 } named
                ? DecisionResponse.Of(named.Take(1)) : _else.Decide(state, decision);
    }

    static readonly CardDefinition Bear = Cards.Vanilla("Test Bear", "{1}{G}", 2, 2, "Bear");

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Eager(), second ?? new Eager(), 0);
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

    static ObjectId Enter(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        Settle(game);
        return id;
    }

    static void Mana(Game game, params (Color Color, int Count)[] mana)
    {
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P0, color, count));
    }

    /// <summary>Activates the source's ability numbered <paramref name="nth"/> among those legal now, the mana already in the pool.</summary>
    static void Activate(Game game, ObjectId source, int nth = 0, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<ActivateAbility>().Where(x => x.Source == source).ElementAt(nth), player);
        Settle(game);
    }

    static void To(Game game, Step step, PlayerId player)
    {
        game.Emit(new StepBegan(step, player));
        Settle(game);
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    static CardDefinition Creature(string name, int power, int toughness, string type = "Bear") => Cards.Vanilla(name, "{1}{G}", power, toughness, type);

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        var other = player == P0 ? P1 : P0;
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(other))));
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Cast(Game game, ObjectId card, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == card), player);
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).Keywords.Contains(keyword);

    static CardDefinition Bolt => Cards.Named("Lightning Bolt");

    static int Cost(Game game, ObjectId card) => game.CostToCast(game.State.Object(card), P0, game.State.Object(card).Card.ManaCost, null).ManaValue;

    static void Spell(Game game, string name, params (Color, int)[] mana)
    {
        var card = Put(game, Cards.Named(name), P0, Zone.Hand);
        Mana(game, mana);
        Cast(game, card);
    }

    static void Turn(Game game, ObjectId planeswalker, string change)
    {
        game.Emit(new CountersChanged(planeswalker, "loyalty", 9));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == planeswalker && x.Text.Contains(change)), P0);
        Settle(game);
    }

    static ObjectId OnLibrary(Game game, string name, PlayerId of)
    {
        var id = Put(game, Cards.Named(name), of, Zone.Library);
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static void Play(Game game, ObjectId card)
    {
        Mana(game, (Color.Red, 5), (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card), P0);
        Settle(game);
    }

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    static void EmptyHand(Game game, PlayerId of)
    {
        foreach (var held in game.State.Player(of).Hand.ToList())
            game.Emit(new ZoneMoved(held, Zone.Hand, Zone.Library, of));
    }

    static void Use(Game game, ObjectId source, params (Color, int)[] mana)
    {
        Mana(game, mana);
        game.Emit(new PriorityGiven(P0));
        Activate(game, source);
    }

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Rock(string name, int value, params string[] types) => Cards.Vanilla(name, $"{{{value}}}", 1, 1) with { Types = [.. types], Subtypes = [] };

    /// <summary>A creature of player zero's hits player one for its power, as combat damage.</summary>
    static ObjectId Hit(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.DealDamage(id, TargetRef.Of(P1), Characteristics.Of(game.State, game.State.Object(id)).Power, true);
        Settle(game);
        return id;
    }

    static List<GameObject> Tokens(Game game, int player) => game.BattlefieldOf(player).Where(x => x.IsToken).ToList();

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Whether the declare blockers step would offer the block.</summary>
    static bool CanBlock(Game game, ObjectId attacker, ObjectId by)
    {
        var (a, b) = (game.State.Object(attacker), game.State.Object(by));
        var (theirs, its) = (Characteristics.Of(game.State, a), Characteristics.Of(game.State, b));
        return (bool)typeof(Game).GetMethod("CanBlock", Hidden).Invoke(null, [its, theirs, b, a])
            && (bool)typeof(Game).GetMethod("RulesAllowBlock", Hidden).Invoke(game, [its, b, theirs, a]);
    }

    /// <summary>The creature attacks player one, and what that sets off resolves.</summary>
    static ObjectId Attack(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [id], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(id, TargetRef.Of(P1))));
        Settle(game);
        return id;
    }

    static void OnTop(Game game, PlayerId player, params ObjectId[] cards) =>
        game.Emit(new LibraryShuffled(player, game.State.Player(player).Library.RemoveRange(cards).InsertRange(0, cards)));

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static bool Playable(Game game, ObjectId card)
    {
        Mana(game, (Color.Red, 5), (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    static ObjectId[] Deck(Game game, PlayerId player, params string[] names)
    {
        var ids = names.Select(x => Put(game, x is "Forest" or "Mountain" ? Cards.Basic(x) : Cards.Named(x), player, Zone.Library)).ToArray();
        OnTop(game, player, ids);
        return ids;
    }

    static bool Is(Game game, ObjectId id, string type) => Traits(game, id) is var traits && (traits.Types.Contains(type) || traits.Subtypes.Contains(type));

    static Game Seeded(int seed, IDecisionMaker first = null)
    {
        var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], [first ?? new Eager(), new Eager()], seed: seed, handSize: 0, shuffle: false);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static List<ActivateAbility> Uses(Game game, ObjectId source)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Link(Game game, ObjectId source, ObjectId card) => game.Emit(new ExiledWith(new ExileLink(source, game.State.Object(source).ZoneChangeCount, card, game.State.Object(card).ZoneChangeCount)));

    static int Hand(Game game) => game.State.Player(P0).Hand.Count;

    static bool CanCast(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card);
    }

    static ObjectId Wear(Game game, string name, PlayerId owner, ObjectId host)
    {
        var id = Put(game, Cards.Named(name), owner);
        game.Emit(new Attached(id, host));
        return id;
    }

    static ObjectId Marked(Game game, CardDefinition card, PlayerId owner, string counter)
    {
        var id = Put(game, card, owner, Zone.Exile);
        game.Emit(new CountersChanged(id, counter, 1));
        return id;
    }

    static CardDefinition Named(string name) => Cards.Named(name);

    static int On(Game game, PlayerId player, Func<GameObject, bool> which) => game.State.Battlefield.Count(x => x.Controller == player && which(x));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static IEnumerable<CastSpell> Casts(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card);
    }

    static ObjectId Top(Game game, CardDefinition card, PlayerId of)
    {
        var id = Put(game, card, of, Zone.Library);
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.Remove(id).Insert(0, id)));
        return id;
    }

    /// <summary>Attacks a planeswalker with everything, or the player.</summary>
    sealed class Strikes(bool walker) : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAttackers attack ? new DecisionResponse(Attacks: attack.Candidates.Select(x => (x, attack.Defenders.First(d => d.IsObject == walker))).ToImmutableList()) : _rest.Decide(state, decision);
    }

    /// <summary>Attacks with nothing and blocks with all it can.</summary>
    sealed class Blocks : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseBlockers blocks => new DecisionResponse(Blocks: blocks.LegalBlocks),
            ChooseAttackers => DecisionResponse.Of(Enumerable.Empty<ObjectId>()),
            _ => _rest.Decide(state, decision),
        };
    }

    static ObjectId Mark(Game game, string name, PlayerId of) => Put(game, Named(name), of);

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Upkeep(Game game, PlayerId whose, int turn)
    {
        game.Emit(new TurnBegan(turn, whose));
        Begin(game, Step.Upkeep, whose);
    }

    /// <summary>Says no once, after so many yeses, to a question that mentions the words given; else as <see cref="Eager"/>.</summary>
    sealed class Upto(int times, string about, int number = 0) : IDecisionMaker
    {
        readonly Eager _else = new();
        int _left = times;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is YesNo asked && asked.Prompt.Contains(about, StringComparison.OrdinalIgnoreCase) ? new DecisionResponse(Yes: _left-- != 0)
            : decision is ChooseNumber && number > 0 ? new DecisionResponse(Number: number) : _else.Decide(state, decision);
    }

    static bool CanAttack(Game game, ObjectId attacker, PlayerId player) =>
        !Characteristics.Of(game.State, game.State.Object(attacker)).Cant("Attack")
        && !(bool)typeof(Game).GetMethod("AttackForbidden", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(game, [Characteristics.Of(game.State, game.State.Object(attacker)), attacker, null, (TargetRef?)TargetRef.Of(player)]);

    static void Raid(Game game, params ObjectId[] attackers)
    {
        Attack(game, attackers);
        Settle(game);
    }

    static CardDefinition Of(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    /// <summary>Chooses the option given where it's offered.</summary>
    sealed class Named_(string option) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && one.Options.IndexOf(option) is >= 0 and var at ? DecisionResponse.Choose(at) : _else.Decide(state, decision);
    }

    [Fact]
    public void Sinister_concierge_suspends_itself_and_another()
    {
        var game = Start(new Eager());
        var concierge = Mark(game, "Sinister Concierge", P0);
        var theirs = Put(game, Bear, P1);
        game.MoveToZone(concierge, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, concierge), In(game, theirs)));
        Assert.Equal((3, 3), (game.State.Object(concierge).CountersOf("time"), game.State.Object(theirs).CountersOf("time")));
        Upkeep(game, P1, 2);
        Assert.Equal((3, 2), (game.State.Object(concierge).CountersOf("time"), game.State.Object(theirs).CountersOf("time")));
        Upkeep(game, P0, 3);
        Assert.Equal(2, game.State.Object(concierge).CountersOf("time"));
    }

    [Fact]
    public void Selective_obliteration_spares_the_chosen_color_and_the_colorless()
    {
        var game = Start(new Named_("Green"), new Named_("Red"));
        var green = Put(game, Bear, P0);
        var red = Put(game, Of("Imp", "{R}", "Creature"), P0);
        var both = Put(game, Of("Both", "{R}{G}", "Creature"), P0);
        var theirs = Put(game, Bear, P1);
        var theirRed = Put(game, Of("Ogre", "{R}", "Creature"), P1);
        var rock = Put(game, Of("Rock", "{2}", "Artifact"), P1);
        game.Emit(new ManaAdded(P0, null, 5));
        Spell(game, "Selective Obliteration");
        Assert.Equal((Zone.Battlefield, Zone.Exile, Zone.Exile), (In(game, green), In(game, red), In(game, both)));
        Assert.Equal((Zone.Exile, Zone.Battlefield, Zone.Battlefield), (In(game, theirs), In(game, theirRed), In(game, rock)));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(3, true)]
    public void Banish_to_another_universe_costs_less_for_the_historic(int mana, bool can)
    {
        var game = Start();
        Put(game, Of("Rock", "{2}", "Artifact"), P0);
        Put(game, Of("Rock", "{2}", "Artifact"), P0);
        Put(game, Bear, P0);
        Put(game, Of("Rock", "{2}", "Artifact"), P1);
        Put(game, Bear, P1);
        var banish = Put(game, Named("Banish to Another Universe"), P0, Zone.Hand);
        Mana(game, (Color.White, mana == 4 ? 2 : 3));
        Assert.Equal(can, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == banish));
    }

    [Fact]
    public void The_fantastic_four_choose_each_only_once_a_turn()
    {
        var game = Start(new Eager());
        Enter(game, "The Fantastic Four");
        Assert.Equal(1, On(game, P0, x => x.IsToken));
        Buy(game, Of("Three", "{3}", "Artifact"), 3);
        Assert.Equal((1, 20), (On(game, P0, x => x.IsToken), Life(game, P1)));
        Buy(game, Of("Four", "{4}", "Artifact"), 4);
        Assert.Equal((1, 17), (On(game, P0, x => x.IsToken), Life(game, P1)));
    }

    /// <summary>Casts <paramref name="card"/> from the hand with <paramref name="mana"/> red mana.</summary>
    static ObjectId Buy(Game game, CardDefinition card, int mana)
    {
        Mana(game, (Color.Red, mana));
        var id = Put(game, card, P0, Zone.Hand);
        Cast(game, id, P0);
        return id;
    }

    [Theory]
    [InlineData("guilty", "guilty", true)]
    [InlineData("guilty", "innocent", false)]
    [InlineData("innocent", "innocent", false)]
    public void Trial_of_a_time_lord_puts_the_guilty_on_the_bottom(string mine, string yours, bool bottom)
    {
        var game = Start(new Named_(mine), new Named_(yours));
        var bear = Put(game, Bear, P1);
        var trial = Enter(game, "Trial of a Time Lord");
        Assert.Equal(Zone.Exile, In(game, bear));
        game.Emit(new CountersChanged(trial, "lore", 2));
        Settle(game);
        game.Emit(new CountersChanged(trial, "lore", 1));
        Settle(game);
        Assert.Equal(bottom ? Zone.Library : Zone.Battlefield, In(game, bear));
        if (bottom)
            Assert.Equal(bear, game.State.Player(P1).Library[^1]);
    }

    [Fact]
    public void Selective_adaptation_takes_one_of_each_keyword()
    {
        var game = Start(new Eager());
        var plain = Top(game, Bear, P0);
        var spike = Top(game, Named("Lava Spike"), P0);
        var angel = Top(game, Named("Serra Angel"), P0);
        var spider = Top(game, Named("Giant Spider"), P0);
        Spell(game, "Selective Adaptation", (Color.Green, 6));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, plain), In(game, spike)));
        Assert.Equal([Zone.Hand, Zone.Battlefield], new[] { In(game, angel), In(game, spider) }.Order(Comparer<Zone>.Create((a, b) => a == b ? 0 : a == Zone.Hand ? -1 : 1)));
    }

    [Fact]
    public void Celestial_judgment_leaves_one_of_each_power()
    {
        var game = Start();
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Put(game, Bear, P1);
        var big = Put(game, Cards.Vanilla("Big", "{4}{G}", 5, 5, "Bear"), P1);
        Spell(game, "Celestial Judgment", (Color.White, 6));
        Assert.Equal(1, On(game, P0, x => x.Card.Name == Bear.Name) + On(game, P1, x => x.Card.Name == Bear.Name));
        Assert.Equal(Zone.Battlefield, In(game, big));
    }

    [Fact]
    public void Teferis_talent_gives_loyalty_at_instant_speed()
    {
        var game = Start(new Eager(face: true));
        var walker = Mark(game, "Jace Beleren", P0);
        game.Emit(new CountersChanged(walker, "loyalty", 20));
        Wear(game, "Teferi's Talent", P0, walker);
        Turn(game, walker, "-12");
        Next(game, P1);
        game.Emit(new StepBegan(Step.Main1, game.State.ActivePlayer));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == walker);
    }

    [Fact]
    public void Zimone_manifests_dread_then_turns_faces_up()
    {
        var game = Start(new Eager());
        Mark(game, "Zimone, Mystery Unraveler", P0);
        Top(game, Bear, P0);
        Top(game, Bear, P0);
        Put(game, Named("Forest"), P0, Zone.Hand);
        Enter(game, "Forest");
        Assert.Equal(1, On(game, P0, x => x.FaceDown));
        Enter(game, "Forest");
        Assert.Equal(0, On(game, P0, x => x.FaceDown));
        Assert.Equal(1, On(game, P0, x => x.Card.Name == Bear.Name));
    }

    [Fact]
    public void Nuka_nuke_launcher_irradiates_the_defenders_spells()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Wear(game, "Nuka-Nuke Launcher", P0, bear);
        Raid(game, bear);
        int Rad(PlayerId p) => game.State.Player(p).Counters?.Where(x => x.Key.Equals("rad", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Value) ?? 0;
        Spells(game, P0);
        Assert.Equal((0, 0), (Rad(P0), Rad(P1)));
        Spells(game, P1);
        Assert.Equal((0, 2), (Rad(P0), Rad(P1)));
        Next(game, P1);
        Spells(game, P1);
        Assert.Equal(4, Rad(P1));
        Next(game, P0);
        Spells(game, P1);
        Assert.Equal(4, Rad(P1));
    }

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
    }

    /// <summary>Has <paramref name="player"/> cast a free artifact.</summary>
    static void Spells(Game game, PlayerId player)
    {
        game.Emit(new StepBegan(Step.Main2, game.State.ActivePlayer));
        var id = Put(game, Named("Lightning Bolt"), player, Zone.Hand);
        game.Emit(new ManaAdded(player, Color.Red, 1));
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id), player);
        Settle(game);
    }

    [Fact]
    public void Netherese_puzzle_ward_draws_for_the_highest_roll()
    {
        var game = Start();
        Mark(game, "Netherese Puzzle-Ward", P0);
        var (drawn, highest) = (0, 0);
        for (var i = 0; i < 24; i++)
        {
            Top(game, Bear, P0);
            var before = game.State.Player(P0).Hand.Count;
            Begin(game, Step.Upkeep, P0);
            drawn += game.State.Player(P0).Hand.Count - before;
            highest += game.LastDieRoll == 4 ? 1 : 0;
        }
        Assert.InRange(highest, 1, 23);
        Assert.Equal(highest, drawn);
    }

    [Theory]
    [InlineData("{X}{G}", 3)]
    [InlineData("{1}{G}", 0)]
    public void The_first_tyrannic_war_grows_what_has_x_in_its_cost(string cost, int counters)
    {
        var game = Start(new Eager());
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Named("Forest"), P0);
        EmptyHand(game, P0);
        var card = Put(game, Cards.Vanilla("Hydra", cost, 1, 1, "Hydra"), P0, Zone.Hand);
        Enter(game, "The First Tyrannic War");
        Assert.Equal(Zone.Battlefield, In(game, card));
        Assert.Equal(1 + counters, Power(game, card));
    }

    [Theory]
    [InlineData("Lightning Bolt", 14, 0)]
    [InlineData("Divination", 20, 3)]
    public void Shiko_and_narset_copy_or_draw(string second, int life, int drawn)
    {
        var game = Start(new Eager(face: true));
        Mark(game, "Shiko and Narset, Unified", P0);
        Spell(game, "Ponder", (Color.Blue, 1));
        var before = game.State.Player(P0).Hand.Count;
        Spell(game, second, second == "Divination" ? (Color.Blue, 3) : (Color.Red, 1));
        Assert.Equal((life, drawn), (Life(game, P1), game.State.Player(P0).Hand.Count - before));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shadow_splits_seconds_with_mana_from_artifacts(bool artifact)
    {
        var game = Start();
        Mark(game, "Shadow the Hedgehog", P0);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == P0).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        if (artifact)
            game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), P0);
        else
            game.Emit(new ManaAdded(P0, Color.Red, 1));
        var rock = Put(game, Of("Rock", "{1}", "Artifact"), P0, Zone.Hand);
        var bolt = Put(game, Named("Lightning Bolt"), P1, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rock), P0);
        Assert.Single(game.State.Stack);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new PriorityGiven(P1));
        Assert.Equal(!artifact, game.LegalActions(P1).OfType<CastSpell>().Any(x => x.Card == bolt));
    }

    [Fact]
    public void Yidris_gives_cascade_to_spells_from_the_hand()
    {
        var game = Start(new Eager(face: true));
        var yidris = Mark(game, "Yidris, Maelstrom Wielder", P0);
        Top(game, Named("Lava Spike"), P0);
        Buy(game, Of("Two", "{2}", "Artifact"), 2);
        Assert.Equal(20, Life(game, P1));
        Hit(game, yidris, P1, 5);
        var after = Life(game, P1);
        Buy(game, Of("Two", "{2}", "Artifact"), 2);
        Assert.Equal(after - 3, Life(game, P1));
        Next(game, P0);
        game.Emit(new StepBegan(Step.Main1, game.State.ActivePlayer));
        Top(game, Named("Lava Spike"), P0);
        Buy(game, Of("Two", "{2}", "Artifact"), 2);
        Assert.Equal(after - 3, Life(game, P1));
    }

    [Fact]
    public void Olinda_leaves_an_odor()
    {
        var game = Start(new Eager());
        var bear = Put(game, Bear, P1);
        var olinda = Enter(game, "Olinda the Oblivious");
        Assert.Equal(1, Counters(game, bear, "odor"));
        game.MoveToZone(olinda, Zone.Exile);
        Upkeep(game, P1, 4);
        Assert.Equal((20, 18), (Life(game, P0), Life(game, P1)));
        game.Emit(new CountersChanged(bear, "odor", -1));
        Upkeep(game, P1, 5);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Become_the_pilot_blocks_only_for_the_owner()
    {
        var game = Start();
        var taken = Put(game, Bear, P1);
        Wear(game, "Become the Pilot", P0, taken);
        Settle(game);
        Attack(game, taken);
        Assert.Equal((P0, 4), (game.State.Object(taken).Controller, Power(game, taken)));
        var own = Put(game, Bear, P0);
        var guard = Put(game, Bear, P1);
        Assert.True(CanBlock(game, taken, guard));
        Wear(game, "Become the Pilot", P0, own);
        Attack(game, own);
        Assert.False(CanBlock(game, own, guard));
    }

    [Theory]
    [InlineData(1, "Forest", "Fish", 1)]
    [InlineData(2, "Forest", "Shark", 3)]
    [InlineData(3, "Forest", "Octopus", 8)]
    [InlineData(3, "Ponder", null, 0)]
    public void Fishers_talent_grows_its_fish(int level, string top, string type, int power)
    {
        var game = Start(new Eager());
        var talent = Mark(game, "Fisher's Talent", P0);
        for (var i = 2; i <= level; i++)
        {
            Mana(game, (Color.Green, 3), (Color.Blue, 3));
            Activate(game, talent);
        }
        Top(game, Named(top), P0);
        var before = Hand(game);
        Begin(game, Step.Upkeep, P0);
        Assert.Equal(before + 1, Hand(game));
        var made = Tokens(game, 0);
        Assert.Equal(type is null ? 0 : 1, made.Count);
        if (type is not null)
            Assert.Equal((true, power), (Is(game, made[0].Id, type), Power(game, made[0].Id)));
    }

    /// <summary>Casts the card, one of its mana from a treasure or not, and the rest from the pool.</summary>
    static void Paid(Game game, PlayerId player, bool treasure, CardDefinition card, int rest = 0)
    {
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == player).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), player);
        if (!treasure)
            game.Emit(new ManaAdded(player, Color.Red, 1));
        if (rest > 0)
            game.Emit(new ManaAdded(player, Color.Red, rest));
        var id = Put(game, card, player, Zone.Hand);
        Cast(game, id, player);
    }
}
