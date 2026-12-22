using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 64: searches taken over, one spell of each type, haunting from the battlefield, and what is left to chance.</summary>
public sealed class CoverageUnitSixtyFourTests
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

    [Fact]
    public void Matoc_exiles_once_when_something_is_dealt_exactly_two()
    {
        var game = Start();
        Put(game, Named("Matoc, Lavamancer"), P0);
        var bear = Put(game, Bear, P0);
        var library = game.State.Player(P0).Library.Count;
        Hit(game, bear, P1, 1);
        Hit(game, bear, P1, 3);
        Assert.Equal(library, game.State.Player(P0).Library.Count);
        Hit(game, bear, P1, 2, combat: false);
        Assert.Equal(library - 1, game.State.Player(P0).Library.Count);
        var exiled = game.State.InZone(Zone.Exile, P0).Last();
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0), x => x is PlayLand land && land.Card == exiled.Id);
        var (one, two) = (Put(game, Creature("Ox", 1, 9, "Ox"), P1), Put(game, Creature("Ox", 1, 9, "Ox"), P1));
        game.DealDamage(bear, TargetRef.Of(one), 2, false);
        game.DealDamage(bear, TargetRef.Of(two), 2, false);
        Settle(game);
        Assert.Equal(library - 2, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void Chira_grows_with_each_thing_left_to_chance()
    {
        var game = Start();
        var chira = Put(game, Named("Chira, All In"), P0);
        void Do(Effect effect, PlayerId who)
        {
            Interpreter.Execute(effect, new EffectContext(game, who, chira, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
            Settle(game);
        }
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Bear, P0, Zone.Hand);
        var you = new PlayerSelector(PlayerKind.You);
        Do(new Discard(you, new Fixed(2), AtRandom: true), P0);
        Assert.Equal((1, 1), (Counters(game, chira), Tokens(game, 0).Count));
        Assert.True(Tokens(game, 0)[0].Tapped);
        Do(new Discard(you, new Fixed(1)), P0);
        Assert.Equal(1, Counters(game, chira));
        Do(new RollDice(you, new Fixed(2), 6), P0);
        Assert.Equal(2, Counters(game, chira));
        Do(new FlipCoin(null, Count: new Fixed(3)), P0);
        Assert.Equal(3, Counters(game, chira));
        Do(new FlipCoin(null, Count: new Fixed(3)), P1);
        Assert.Equal(3, Counters(game, chira));
    }

    [Fact]
    public void Opposition_agent_takes_what_opponents_search_for()
    {
        var game = Start(new Fed("Craw Wurm"), new Fed("Llanowar Elves"));
        Landless(game, P0);
        Put(game, Named("Opposition Agent"), P0);
        var (wurm, elves) = (Put(game, Named("Craw Wurm"), P1, Zone.Library), Put(game, Named("Llanowar Elves"), P1, Zone.Library));
        var tutor = Put(game, Named("Diabolic Tutor"), P1, Zone.Hand);
        EmptyHand(game, P1);
        game.MoveToZone(tutor, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Black, 4));
        Cast(game, tutor, P1);
        Assert.Equal((Zone.Exile, Zone.Library, 0), (In(game, wurm), In(game, elves), game.State.Player(P1).Hand.Count));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Red, 6));
        Assert.True(CanCast(game, wurm));
        Cast(game, wurm);
        Assert.Equal((Zone.Battlefield, P0), (In(game, wurm), game.State.Object(wurm).Controller));
    }

    [Fact]
    public void Opposition_agent_leaves_its_controllers_searches_alone()
    {
        var game = Start(new Fed("Craw Wurm"));
        Put(game, Named("Opposition Agent"), P0);
        EmptyHand(game, P0);
        var wurm = Put(game, Named("Craw Wurm"), P0, Zone.Library);
        Spell(game, "Diabolic Tutor", (Color.Black, 4));
        Assert.Equal(Zone.Hand, In(game, wurm));
    }

    [Fact]
    public void Aminatous_augury_casts_one_spell_of_each_type()
    {
        var game = Start();
        Landless(game, P0);
        var (one, two) = (Put(game, Creature("Ape", 2, 2, "Ape"), P0, Zone.Library), Put(game, Creature("Cat", 2, 2, "Cat"), P0, Zone.Library));
        var both = Put(game, Rock("Golem", 7, "Artifact", "Creature"), P0, Zone.Library);
        var relic = Put(game, Rock("Relic", 7, "Artifact"), P0, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), P0, Zone.Library);
        OnTop(game, P0, one, two, both, relic, forest);
        Spell(game, "Aminatou's Augury", (Color.Blue, 8));
        Assert.Equal((Zone.Battlefield, Zone.Exile), (In(game, forest), In(game, one)));
        Landless(game, P0);
        Assert.True(CanCast(game, two) && CanCast(game, both) && CanCast(game, relic));
        Cast(game, one);
        Assert.Equal(Zone.Battlefield, In(game, one));
        Assert.False(CanCast(game, two));
        Assert.True(CanCast(game, both));
        Cast(game, both);
        Assert.False(CanCast(game, relic));
        Next(game, P1);
        Assert.False(CanCast(game, relic));
    }

    [Fact]
    public void Rootwater_matriarch_keeps_a_creature_while_its_enchanted()
    {
        var game = Start();
        var matriarch = Put(game, Named("Rootwater Matriarch"), P0);
        var bear = Put(game, Bear, P1);
        var aura = Wear(game, "Holy Strength", P1, bear);
        Activate(game, matriarch);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        game.MoveToZone(aura, Zone.Graveyard);
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void Old_man_of_the_sea_keeps_a_creature_while_its_no_stronger()
    {
        var game = Start();
        var man = Put(game, Named("Old Man of the Sea"), P0);
        var bear = Put(game, Bear, P1);
        Activate(game, man);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void Shield_broker_keeps_a_creature_while_its_shielded()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        Enter(game, "Shield Broker");
        Assert.Equal((1, P0), (Counters(game, bear, "shield"), game.State.Object(bear).Controller));
        game.Emit(new CountersChanged(bear, "shield", -1));
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void Subjugate_the_hobbits_takes_the_small_ones()
    {
        var game = Start();
        var (small, large) = (Put(game, Bear, P1), Put(game, Named("Craw Wurm"), P1));
        Spell(game, "Subjugate the Hobbits", (Color.Blue, 10));
        Assert.Equal((P0, P1), (game.State.Object(small).Controller, game.State.Object(large).Controller));
    }

    [Fact]
    public void Slash_the_ranks_destroys_creatures_and_planeswalkers()
    {
        var game = Start();
        var (mine, theirs, rock) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Rock("Relic", 1, "Artifact"), P1));
        Spell(game, "Slash the Ranks", (Color.White, 10));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Battlefield), (In(game, mine), In(game, theirs), In(game, rock)));
    }

    [Fact]
    public void Lozhan_deals_the_mana_value_of_adventures_and_dragons()
    {
        var game = Start(new Aims(P1));
        Mark(game, "Lozhan, Dragons' Legacy", P0);
        Buy(game, Cards.Vanilla("Wyrm", "{4}", 4, 4, "Dragon"), 4);
        Assert.Equal(16, Life(game, P1));
        Buy(game, Cards.Vanilla("Ape", "{4}", 4, 4, "Ape"), 4);
        Assert.Equal(16, Life(game, P1));
        Mana(game, (Color.Blue, 2));
        // The adventure is the adventure spell, not the creature it's on.
        var borrower = Put(game, Named("Brazen Borrower // Petty Theft"), P0, Zone.Hand);
        Put(game, Bear, P1);
        Mana(game, (Color.Red, 1));
        game.Take(Ways(game, borrower).First(x => x.Alternative != -1), P0);
        Settle(game);
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 2)]
    public void Peregrine_dynamo_copies_an_ability_of_a_legendary_source(bool legendary, int life)
    {
        var game = Start(new Aims(P1));
        var dynamo = Put(game, Named("The Peregrine Dynamo"), P0);
        var source = Put(game, Named("Prodigal Sorcerer") with { Supertypes = legendary ? ["Legendary"] : [] }, P0);
        Mana(game, (Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        game.Emit(new PriorityGiven(P0));
        var copying = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == dynamo);
        Assert.Equal(legendary, copying is not null);
        if (copying is not null)
            game.Take(copying, P0);
        Settle(game);
        Assert.Equal(20 - life / 2, Life(game, P1));
    }

    [Fact]
    public void Kaya_haunts_a_creature_until_it_leaves()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var other = Put(game, Creature("Ox", 1, 9, "Ox"), P1);
        var kaya = Put(game, Named("Kaya, Ghost Haunter"), P0);
        game.Emit(new CountersChanged(kaya, "loyalty", 9));
        Activate(game, kaya, 1);
        Next(game, P0);
        Begin(game, Step.Main1);
        Activate(game, kaya, 2);
        Next(game, P0);
        Upkeep(game, P0, game.State.Turn + 1);
        Assert.Equal((20, P1), (Life(game, P1), game.State.Object(bear).Controller));
        Begin(game, Step.Main1);
        Activate(game, kaya, 0);
        Assert.Equal(Zone.Exile, In(game, kaya));
        var haunted = game.State.Battlefield.Single(x => Filters.Designated(game.State, x, "Haunted"));
        Upkeep(game, P0, game.State.Turn + 1);
        Assert.Equal((17, P0), (Life(game, P1), game.State.Object(haunted.Id).Controller));
        Assert.Equal(P1, game.State.Object(haunted.Id == bear ? other : bear).Controller);
        game.MoveToZone(haunted.Id, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (In(game, kaya), game.State.Object(kaya).Controller));
        Assert.True(Counters(game, kaya, "loyalty") > 0);
    }
}
