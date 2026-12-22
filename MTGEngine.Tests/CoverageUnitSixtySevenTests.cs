using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 67: the last cards on the list, and playable cards that did more or less than they say.</summary>
public sealed class CoverageUnitSixtySevenTests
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

    /// <summary>Casts <paramref name="card"/> from the hand with <paramref name="mana"/> red mana.</summary>
    static ObjectId Buy(Game game, CardDefinition card, int mana)
    {
        Mana(game, (Color.Red, mana));
        var id = Put(game, card, P0, Zone.Hand);
        Cast(game, id, P0);
        return id;
    }

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
    }

    /// <summary>Says yes, picks the highest number and every target there is.</summary>
    sealed class Most : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseTargets targets => new DecisionResponse(Targets: targets.Candidates.Take(targets.Max).ToImmutableList()),
                _ => _else.Decide(state, decision),
            };
    }

    /// <summary>Takes away <paramref name="player"/>'s lands, so only the mana given pays.</summary>
    static void Landless(Game game, PlayerId player)
    {
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == player).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        game.Emit(new PoolEmptied(player));
    }

    /// <summary>P1's untap step, taken as the game takes it.</summary>
    static void Untaps(Game game)
    {
        Next(game, P1);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
    }

    /// <summary>The ways P0 may cast <paramref name="card"/> now.</summary>
    static List<CastSpell> Ways(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
    }

    /// <summary>Chooses <paramref name="number"/> whenever a number is asked for.</summary>
    sealed class Says(int number) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseNumber ? new DecisionResponse(Number: number) : _else.Decide(state, decision);
    }

    /// <summary>Targets <paramref name="player"/> whenever they can be.</summary>
    sealed class Aims(PlayerId player) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Contains(TargetRef.Of(player)) ? DecisionResponse.Of([TargetRef.Of(player)]) : _else.Decide(state, decision);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    static void Mana(Game game, PlayerId who, int amount) => game.Emit(new ManaAdded(who, Color.Red, amount, null));

    /// <summary>Answers what is chosen from a list by its words, in order; the rest as the eager player does.</summary>
    sealed class Picks(params string[] words) : IDecisionMaker
    {
        readonly Queue<string> _words = new(words);
        readonly Eager _else = new(face: true);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && _words.Count > 0 && one.Options.IndexOf(_words.Peek()) is >= 0 and var index && _words.Dequeue() is not null
                ? DecisionResponse.Choose(index) : _else.Decide(state, decision);
    }

    static CardDefinition Printed(string name) => Cards.Named(name);

    /// <summary>Casts a card from where it is: from the hand with mana to spare, from elsewhere for nothing.</summary>
    static void FreeCast(Game game, ObjectId card)
    {
        if (In(game, card) == Zone.Hand)
            Mana(game, [.. Colors.All.Select(x => (x, 4))]);
        else
            game.Emit(new PermissionGranted(new PlayPermission(card, P0, game.State.Object(card).ZoneChangeCount, game.State.Turn, Free: true)));
        Cast(game, card);
    }

    static bool Goaded(Game game, ObjectId id) => Filters.Designated(game.State, game.State.Object(id), "Goaded");

    static CardDefinition Mv(string name, int value, params string[] types) => Rock(name, value, types);

    [Fact]
    public void Muldrotha_casts_one_spell_of_each_permanent_type()
    {
        var game = Start();
        Put(game, Printed("Muldrotha, the Gravetide"), P0);
        var first = Put(game, Bear, P0, Zone.Graveyard);
        var second = Put(game, Bear, P0, Zone.Graveyard);
        var golem = Put(game, Mv("Golem", 1, "Artifact", "Creature"), P0, Zone.Graveyard);
        var ring = Put(game, Mv("Ring", 1, "Artifact"), P0, Zone.Graveyard);
        var bolt = Put(game, Bolt, P0, Zone.Graveyard);
        Mana(game, (Color.Green, 9), (Color.Red, 3));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((true, false), (CanCast(game, first), CanCast(game, bolt)));
        Cast(game, first);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((false, true, true), (CanCast(game, second), CanCast(game, golem), CanCast(game, ring)));
        // The creature is used, so the golem is cast as the artifact.
        Cast(game, golem);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((false, false), (CanCast(game, second), CanCast(game, ring)));
        Next(game, P0);
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((true, true), (CanCast(game, second), CanCast(game, ring)));
        var land = Put(game, Cards.Basic("Forest"), P0, Zone.Graveyard);
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == land);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void The_first_time_each_turn_counts_from_before_it_came(bool gainedBefore, int counters)
    {
        var game = Start();
        if (gainedBefore)
            game.ChangeLife(P0, 2, "gain");
        game.ChangeLife(P1, 2, "gain");
        var cleric = Put(game, Printed("Cleric of Life's Bond"), P0);
        game.ChangeLife(P0, 1, "gain");
        Settle(game);
        Assert.Equal(counters, Counters(game, cleric));
        game.ChangeLife(P0, 1, "gain");
        Settle(game);
        Assert.Equal(counters, Counters(game, cleric));
        Next(game, P0);
        game.ChangeLife(P0, 1, "gain");
        Settle(game);
        Assert.Equal(counters + 1, Counters(game, cleric));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Orzhov_advokist_holds_back_who_took_counters(bool theirs)
    {
        var game = Start(null, new Eager(theirs));
        var advokist = Put(game, Printed("Orzhov Advokist"), P0);
        var bear = Put(game, Bear, P1);
        Upkeep(game, P0, game.State.Turn + 1);
        Assert.Equal((2, theirs ? 2 : 0), (Counters(game, advokist), Counters(game, bear)));
        Next(game, P1);
        Assert.Equal(!theirs, CanAttack(game, bear, P0));
        Next(game, P0);
        Assert.True(CanAttack(game, advokist, P1));
    }

    [Theory]
    [InlineData("Delver of Secrets // Insectile Aberration", 1)]
    [InlineData("Shock", 0)]
    [InlineData("Darksteel Citadel", 1)]
    public void Pyrulea_draws_a_land_or_a_double_faced_card(string name, int drawn)
    {
        var game = Start(new Fed("nothing"));
        EmptyHand(game, P0);
        foreach (var card in game.State.Player(P0).Library.ToList())
            game.MoveToZone(card, Zone.Exile);
        for (var i = 0; i < 5; i++)
            Put(game, Printed(name), P0, Zone.Library);
        Enter(game, "Invasion of Pyrulea // Gargantuan Slabhorn");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Baeloth_goads_the_weaker()
    {
        var game = Start();
        var baeloth = Put(game, Printed("Baeloth Barrityl, Entertainer"), P0);
        var weak = Put(game, Creature("Weak", 1, 1), P1);
        var strong = Put(game, Creature("Strong", 5, 5), P1);
        var mine = Put(game, Creature("Mine", 1, 1), P0);
        Assert.Equal((true, false, false), (Goaded(game, weak), Goaded(game, strong), Goaded(game, mine)));
        Assert.True(Now(game, weak).Cant("MustAttack"));
        game.Emit(new CountersChanged(baeloth, "+1/+1", 9));
        Assert.True(Goaded(game, strong));
    }

    [Fact]
    public void Cryptic_spires_make_the_colors_circled()
    {
        var spires = Printed("Cryptic Spires");
        var game = GameExtensions.Started(Cards.DeckOf("A", (spires, 20), (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (spires, 40)), new Picks("Blue", "Red"), new Picks("White", "Green"), 0);
        string Makes(PlayerId player) => string.Join(",", game.State.Objects.Values.Where(x => x.Owner == player && x.Card.Name == "Cryptic Spires")
            .Select(x => string.Concat(x.Card.Abilities.OfType<ActivatedAbility>().Select(a => a.Effect).OfType<AddMana>().Single().Options.Cast<ManaAmount>().SelectMany(m => m.Symbols))).Distinct());
        Assert.Equal(("{u}{r}", "{w}{g}"), (Makes(P0), Makes(P1)));
    }

    [Fact]
    public void Tinybones_casts_with_any_mana()
    {
        var game = Start(new Fed("White Knight"));
        var tiny = Put(game, Printed("Tinybones, the Pickpocket"), P0);
        var knight = Put(game, Cards.Vanilla("White Knight", "{W}{W}", 2, 2, "Knight"), P1, Zone.Graveyard);
        Mana(game, (Color.Black, 2));
        Hit(game, tiny, P1, 1);
        Assert.Equal((Zone.Battlefield, P0), (In(game, knight), game.State.Object(knight).Controller));
    }

    [Fact]
    public void Mutated_cultist_makes_the_next_spell_cheaper()
    {
        var game = Start(new Fed("Test Bear"));
        var bear = Put(game, Bear, P1);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        game.Emit(new CountersChanged(bear, "stun", 1));
        FreeCast(game, Put(game, Printed("Mutated Cultist"), P0, Zone.Hand));
        Assert.Equal((0, 0), (Counters(game, bear), Counters(game, bear, "stun")));
        var golem = Put(game, Mv("Golem", 6, "Artifact"), P0, Zone.Hand);
        Assert.Equal(3, Cost(game, golem));
        FreeCast(game, Put(game, Bear, P0, Zone.Hand));
        Assert.Equal(6, Cost(game, golem));
    }

    [Fact]
    public void Mutated_cultist_takes_an_opponents_counters()
    {
        var game = Start(new Aims(P1));
        game.Emit(new PoisonChanged(P1, 3));
        game.Emit(new PlayerCountersChanged(P1, "experience", 1));
        FreeCast(game, Put(game, Printed("Mutated Cultist"), P0, Zone.Hand));
        Assert.Equal((0, 0), (game.State.Player(P1).Poison, game.State.Player(P1).CountersOf("experience")));
        Assert.Equal(2, Cost(game, Put(game, Mv("Golem", 6, "Artifact"), P0, Zone.Hand)));
    }

    [Fact]
    public void Quistis_casts_now_with_any_mana_or_not_at_all()
    {
        var game = Start(new Fed("Shock", yes: false));
        var shock = Put(game, Printed("Shock"), P1, Zone.Graveyard);
        Mana(game, (Color.Black, 1));
        Enter(game, "Quistis Trepe");
        game.Emit(new PriorityGiven(P0));
        Assert.False(CanCast(game, shock));
        var willing = Start(new Fed("Shock"));
        shock = Put(willing, Printed("Shock"), P1, Zone.Graveyard);
        Mana(willing, (Color.Black, 1));
        Enter(willing, "Quistis Trepe");
        Assert.Equal(Zone.Exile, In(willing, shock));
    }

    [Theory]
    [InlineData(3, 3, 2)]
    [InlineData(4, 3, 1)]
    public void Invoke_calamity_counts_the_total(int first, int second, int cast)
    {
        var game = Start(new Eager(face: true));
        var draws = Printed("Divination");
        var one = Put(game, draws with { Name = "One", ManaCost = ManaCost.Parse($"{{{first}}}") }, P0, Zone.Graveyard);
        var two = Put(game, draws with { Name = "Two", ManaCost = ManaCost.Parse($"{{{second}}}") }, P0, Zone.Graveyard);
        EmptyHand(game, P0);
        FreeCast(game, Put(game, Printed("Invoke Calamity"), P0, Zone.Hand));
        Assert.Equal(cast, new[] { one, two }.Count(x => In(game, x) == Zone.Exile));
        Assert.Equal(2 * cast, Hand(game));
    }
}
