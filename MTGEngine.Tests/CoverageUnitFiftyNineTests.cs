using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 59: control passed back and forth, numbers guessed, lands made basic, and cards with one opponent to ask.</summary>
public sealed class CoverageUnitFiftyNineTests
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Slicer_is_lent_out_or_converts(bool lend)
    {
        var game = Start(new Eager(yes: lend));
        var slicer = Mark(game, "Slicer, Hired Muscle // Slicer, High-Speed Antagonist", P0);
        game.Emit(new Tapped(slicer));
        Upkeep(game, P1, 2);
        var now = game.State.Object(slicer);
        Assert.Equal((lend ? P1 : P0, !lend, lend, lend), (now.Controller, now.Tapped, Now(game, slicer).Cant("BeSacrificed"), !now.Transformed));
        if (!lend)
            return;
        Next(game, P0);
        Assert.Equal(P0, game.State.Object(slicer).Controller);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gandalf_copies_what_shares_a_type(bool shares)
    {
        var game = Start();
        Mark(game, "Gandalf, Westward Voyager", P0);
        Top(game, shares ? Bear : Cards.Basic("Plains"), P1);
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        Buy(game, Cards.Vanilla("Big Bear", "{5}", 5, 5, "Bear"), 5);
        Assert.Equal((shares ? 2 : 1, shares ? 0 : 1, shares ? 1 : 0), (On(game, P0, x => x.Card.Name == "Big Bear"), Hand(game), game.State.Player(P1).Hand.Count));
    }

    [Fact]
    public void Scarlet_witch_casts_what_she_exiled()
    {
        var game = Start(new Eager(face: true));
        var witch = Mark(game, "Scarlet Witch, Chaotic Avenger", P0);
        var bear = Top(game, Bear, P0);
        var bolt = Top(game, Bolt, P0);
        var life = Life(game, P1);
        Hit(game, witch, P1, 3);
        Assert.Equal((life - 6, Zone.Exile, Zone.Graveyard), (Life(game, P1), In(game, bear), In(game, bolt)));
    }

    [Fact]
    public void Lady_loki_deals_the_difference()
    {
        var game = Start();
        Mark(game, "Lady Loki, Agent of Chaos", P0);
        var six = Top(game, Cards.Vanilla("Six", "{6}", 6, 6), P0);
        var target = Put(game, Creature("Target", 1, 9), P1);
        var life = Life(game, P1);
        Buy(game, Cards.Vanilla("Cheap", "{2}", 1, 1), 2);
        Assert.Equal(life, Life(game, P1));
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, bolt);
        Assert.Equal((life - 5, Zone.Exile, Zone.Battlefield, 0), (Life(game, P1), In(game, bolt), In(game, six), game.State.Object(target).Damage));
        Buy(game, Bolt, 1);
        Assert.Equal((3, 1), (Math.Max(game.State.Object(target).Damage, life - 5 - Life(game, P1)), game.State.Player(P0).Graveyard.Count(x => game.State.Object(x).Card.Name == Bolt.Name)));
    }

    [Fact]
    public void Itazura_burns_for_the_number_and_shares_the_cards()
    {
        var game = Start(new Eager(), new Says(4));
        var forest = Top(game, Cards.Basic("Forest"), P0);
        var other = Top(game, Cards.Basic("Island"), P0);
        var bear = Top(game, Bear, P0);
        Mark(game, "Itazura, Lingering Wick", P0);
        var life = Life(game, P1);
        Upkeep(game, P0, 3);
        Assert.Equal((life - 4, Zone.Battlefield, P1), (Life(game, P1), In(game, bear), game.State.Object(bear).Controller));
        Assert.Equal(1, new[] { forest, other }.Count(x => In(game, x) == Zone.Hand));
    }

    [Fact]
    public void Rukarumel_makes_them_the_chosen_type()
    {
        var game = Start(new Named_("Goblin"));
        Enter(game, "Rukarumel, Biologist");
        var bear = Put(game, Bear, P0);
        var held = Put(game, Bear, P0, Zone.Hand);
        var theirs = Put(game, Bear, P1);
        Assert.Equal((true, true, true, false), (Is(game, bear, "Goblin"), Is(game, bear, "Bear"), Is(game, held, "Goblin"), Is(game, theirs, "Goblin")));
    }

    [Fact]
    public void Rootpath_purifier_makes_lands_basic()
    {
        var game = Start();
        Mark(game, "Rootpath Purifier", P0);
        var land = Mark(game, "Mutavault", P0);
        var deep = OnLibrary(game, "Mutavault", P0);
        var theirs = Mark(game, "Mutavault", P1);
        Assert.Equal((true, true, false), (Now(game, land).Supertypes.Contains("Basic"), Now(game, deep).Supertypes.Contains("Basic"), Now(game, theirs).Supertypes.Contains("Basic")));
        foreach (var other in game.State.Player(P0).Library.Where(x => x != deep).ToList())
            game.MoveToZone(other, Zone.Graveyard);
        Spell(game, "Rampant Growth", (Color.Green, 2));
        Assert.Equal(Zone.Battlefield, In(game, deep));
    }

    [Fact]
    public void Commander_liara_casts_from_exile_for_less()
    {
        var game = Start();
        Landless(game, P0);
        var liara = Mark(game, "Commander Liara Portyr", P0);
        var three = Top(game, Cards.Vanilla("Three", "{3}", 3, 3), P0);
        Attack(game, liara);
        Assert.Equal(Zone.Exile, In(game, three));
        Begin(game, Step.Main2, P0);
        Mana(game, (Color.Red, 1));
        Assert.False(CanCast(game, three));
        Mana(game, (Color.Red, 1));
        Assert.True(CanCast(game, three));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Galactus_attacks_without_his_herald(bool herald)
    {
        var game = Start();
        var galactus = Mark(game, "Galactus, Devourer of Worlds", P0);
        if (herald)
            Put(game, Creature("Silver Surfer, Galactus's Herald", 3, 3), P0);
        Assert.Equal(!herald, (bool)typeof(Game).GetMethod("HadToAttack", Hidden).Invoke(null, [game.State, galactus]));
    }

    [Fact]
    public void Inniaz_trades_a_permanent_each_way()
    {
        var game = Start();
        var birds = Enumerable.Range(0, 3).Select(_ => Mark(game, "Ornithopter", P0)).ToArray();
        Mark(game, "Inniaz, the Gale Force", P0);
        var theirs = Put(game, Rock("Their Rock", 2, "Artifact"), P1);
        Attack(game, birds);
        Assert.Equal((P0, 1), (game.State.Object(theirs).Controller, On(game, P1, x => !x.Card.IsLand)));
    }

    [Fact]
    public void Aminatou_swaps_every_nonland_permanent()
    {
        var game = Start();
        var aminatou = Mark(game, "Aminatou, the Fateshifter", P0);
        var (a, b, c) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Bear, P1));
        Turn(game, aminatou, "6");
        Assert.Equal((P1, P0, P0, P0), (game.State.Object(a).Controller, game.State.Object(b).Controller, game.State.Object(c).Controller, game.State.Object(aminatou).Controller));
    }

    [Fact]
    public void Hot_pursuit_suspects_and_goads_while_it_stays()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var pursuit = Enter(game, "Hot Pursuit");
        var goaded = MTGEngine.Core.Filters.Designations.Contains("Goaded");
        Assert.True(goaded && Has(game, bear, "Menace"));
        var forced = typeof(Game).GetMethod("HadToAttack", Hidden);
        for (var turn = 0; turn < 4; turn++)
            Next(game, turn % 2 == 0 ? P1 : P0);
        Assert.True((bool)forced.Invoke(null, [game.State, bear]));
        game.MoveToZone(pursuit, Zone.Graveyard);
        Settle(game);
        Assert.False((bool)forced.Invoke(null, [game.State, bear]));
    }

    [Fact]
    public void Araumi_gives_encore()
    {
        var game = Start(new Fed("Forest"));
        Landless(game, P0);
        var araumi = Mark(game, "Araumi of the Dead Tide", P0);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        var food = Mark(game, "Forest", P0);
        game.MoveToZone(food, Zone.Graveyard);
        Activate(game, araumi);
        Mana(game, (Color.Green, 2));
        var spare = In(game, bear) == Zone.Graveyard;
        Assert.True(spare);
        Activate(game, bear);
        Assert.Single(Tokens(game, 0));
        Assert.Equal(Zone.Exile, In(game, bear));
    }

    [Fact]
    public void Benthic_anomaly_copies_their_creature_as_an_eldrazi()
    {
        var game = Start();
        Put(game, Creature("Theirs", 3, 4), P1);
        Spell(game, "Benthic Anomaly", (Color.Blue, 7));
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal((3, 4, true, false, 0), (Power(game, token.Id), Now(game, token.Id).Toughness, Is(game, token.Id, "Eldrazi"), Is(game, token.Id, "Bear"), Now(game, token.Id).Colors.Count));
    }

    [Fact]
    public void Become_anonymous_cloaks_three()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Spell(game, "Become Anonymous", (Color.Blue, 4));
        var cloaked = game.State.Battlefield.Where(x => x.Controller == P0 && x.FaceDown).ToList();
        Assert.Equal((3, true, true), (cloaked.Count, cloaked.All(x => x.Tapped), cloaked.Any(x => x.Id == bear)));
        Assert.All(cloaked, x => Assert.True(Has(game, x.Id, "Ward")));
    }

    [Fact]
    public void The_city_keeps_everything_phased_out()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var city = Enter(game, "The City on the Edge of Forever");
        if (Counters(game, city, "lore") == 0)
        {
            game.Emit(new CountersChanged(city, "lore", 1));
            Settle(game);
        }
        Assert.True(game.State.Object(bear).PhasedOut);
        var human = Assert.Single(Tokens(game, 0));
        Untaps(game);
        Assert.True(game.State.Object(bear).PhasedOut);
        game.MoveToZone(human.Id, Zone.Graveyard);
        Untaps(game);
        Assert.False(game.State.Object(bear).PhasedOut);
    }

    [Fact]
    public void Sokrates_turns_combat_damage_into_cards()
    {
        var game = Start(new Fed("Test Bear"));
        var bear = Put(game, Bear, P0);
        var sokrates = Mark(game, "Sokrates, Athenian Teacher", P0);
        Activate(game, sokrates);
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var life = Life(game, P1);
        Hit(game, bear, P1, 5);
        Assert.Equal((life, 2, 2), (Life(game, P1), Hand(game), game.State.Player(P1).Hand.Count));
        Hit(game, bear, P1, 1, combat: false);
        Assert.Equal(life - 1, Life(game, P1));
    }

    [Fact]
    public void Ulalek_copies_the_eldrazi()
    {
        var game = Start();
        Landless(game, P0);
        Mark(game, "Ulalek, Fused Atrocity", P0);
        Mark(game, "Wastes", P0);
        Mark(game, "Wastes", P0);
        Buy(game, Cards.Vanilla("Test Eldrazi", "{2}", 2, 2, "Eldrazi"), 2);
        Assert.Equal(2, On(game, P0, x => x.Card.Name == "Test Eldrazi"));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Gollum_remembers_who_he_struck(bool struck, int lost)
    {
        var game = Start();
        var gollum = Mark(game, "Gollum, Obsessed Stalker", P0);
        if (struck)
            Hit(game, gollum, P1, 1);
        Next(game, P1);
        Next(game, P0);
        game.ChangeLife(P0, 3, "gain");
        var life = Life(game, P1);
        Begin(game, Step.End, P0);
        Assert.Equal(life - lost, Life(game, P1));
    }

    [Fact]
    public void Miss_highwater_offers_a_contract_once()
    {
        var game = Start();
        var miss = Mark(game, "Miss Highwater", P0);
        EmptyHand(game, P1);
        Put(game, Bear, P1, Zone.Hand);
        Hit(game, miss, P1, 1);
        Assert.Equal(7, game.State.Player(P1).Hand.Count);
        EmptyHand(game, P1);
        Put(game, Bear, P1, Zone.Hand);
        Hit(game, miss, P1, 1);
        Assert.Single(game.State.Player(P1).Hand);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(3, false)]
    public void The_toymakers_trap_springs_on_a_right_guess(int guess, bool right)
    {
        var game = Start(new Eager(), new Eager(option: guess));
        var trap = Mark(game, "The Toymaker's Trap", P0);
        EmptyHand(game, P0);
        var life = Life(game, P1);
        Upkeep(game, P0, 3);
        Assert.Equal((right ? Zone.Graveyard : Zone.Battlefield, right ? life : life - guess - 1, right ? 0 : 1), (In(game, trap), Life(game, P1), Hand(game)));
        if (right)
            return;
        Upkeep(game, P0, 5);
        Assert.Equal("1,2", game.State.Object(trap).Chosen("SecretlyChosen"));
    }

    [Fact]
    public void Saruman_recasts_from_their_graveyard()
    {
        var game = Start(new Eager(face: true));
        Mark(game, "Saruman of Many Colors", P0);
        var bolt = Put(game, Bolt, P1, Zone.Graveyard);
        var tomb = Put(game, Cards.Vanilla("Dear", "{4}", 0, 0) with { Types = ["Sorcery"], Subtypes = [] }, P1, Zone.Graveyard);
        Buy(game, Cards.Vanilla("Cheap", "{2}", 1, 1), 2);
        var life = Life(game, P1);
        Assert.Equal(Zone.Graveyard, In(game, bolt));
        Buy(game, Cards.Vanilla("Cheap", "{2}", 1, 1), 2);
        Assert.Equal((life - 3, Zone.Exile, Zone.Graveyard), (Life(game, P1), In(game, bolt), In(game, tomb)));
    }
}
