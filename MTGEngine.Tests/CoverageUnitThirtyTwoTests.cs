using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 32: what was exiled, counters of a kind for everyone else, and a tenth of the creatures.</summary>
public sealed class CoverageUnitThirtyTwoTests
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gorex_gives_one_back(bool dies)
    {
        var game = Start();
        var gorex = Put(game, Cards.Named("Gorex, the Tombshell"), P0);
        var fodder = new[] { Put(game, Bear, P0, Zone.Exile), Put(game, Bear, P0, Zone.Exile) };
        foreach (var card in fodder)
            Link(game, gorex, card);
        if (dies)
            game.MoveToZone(gorex, Zone.Graveyard);
        else
            Attack(game, gorex);
        Settle(game);
        Assert.Equal(1, fodder.Count(x => In(game, x) == Zone.Hand));
    }

    [Fact]
    public void Saddlebrute_hurries_everyone()
    {
        var game = Start(new Eager(), new PassiveAgent());
        Put(game, Cards.Named("Frenzied Saddlebrute"), P0);
        var bear = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(bear, Bear, P0, P0, Zone.Hand)));
        game.MoveToZone(bear, Zone.Battlefield, P0);
        Assert.True(Traits(game, bear).Cant("AttackAsThoughHaste"));
        Assert.False(Has(game, bear, "Haste"));
    }

    [Fact]
    public void Laelia_grows_by_exile()
    {
        var game = Start();
        var laelia = Put(game, Cards.Named("Laelia, the Blade Reforged"), P0);
        Attack(game, laelia);
        Assert.Equal(1, Counters(game, laelia));
        game.MoveToZone(Put(game, Bear, P0, Zone.Graveyard), Zone.Exile);
        Settle(game);
        Assert.Equal(2, Counters(game, laelia));
        game.MoveToZone(Put(game, Bear, P1, Zone.Graveyard), Zone.Exile);
        game.MoveToZone(Put(game, Bear, P0, Zone.Hand), Zone.Exile);
        Settle(game);
        Assert.Equal(2, Counters(game, laelia));
    }

    [Fact]
    public void Fast_can_be_blocked_only_by_the_fast()
    {
        var game = Start();
        var runner = Put(game, Bear, P0);
        var (slow, quick) = (Put(game, Bear, P1), Put(game, Cards.Named("Raging Goblin"), P1));
        var fast = Put(game, Cards.Named("Fast // Furious"), P0, Zone.Hand);
        // Its targets are the opponent's first: aim at the one to be blocked by the others.
        Mana(game, (Color.Red, 2));
        Cast(game, fast);
        var hasty = new[] { runner, slow, quick }.Single(x => game.State.Temporary.Any(e => e.Target == x));
        Assert.True(Has(game, hasty, "Haste"));
        var others = new[] { runner, slow, quick }.Where(x => x != hasty).ToList();
        Assert.All(others, x => Assert.Equal(Has(game, x, "Haste"), CanBlock(game, hasty, x)));
        Assert.Contains(others, x => !Has(game, x, "Haste"));
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 2)]
    public void Stampede_draws_for_each_player_hit(bool them, bool you, int cards)
    {
        var game = Start();
        Spell(game, "Vivien's Stampede", (Color.Green, 6));
        if (them)
            Hit(game, Put(game, Bear, P0), P1, 1);
        if (you)
            Hit(game, Put(game, Bear, P1), P0, 1);
        var hand = game.P0().Hand.Count;
        Begin(game, Step.Main2);
        Assert.Equal(hand + cards, game.P0().Hand.Count);
    }

    [Fact]
    public void Conduit_empties_the_hand()
    {
        var game = Start();
        var conduit = Put(game, Cards.Named("Aetherflux Conduit"), P0);
        EmptyHand(game, P0);
        var (one, two) = (Put(game, Bear, P0, Zone.Hand), Put(game, Cards.Named("Serra Angel"), P0, Zone.Hand));
        game.Emit(new EnergyChanged(P0, 49));
        Assert.Empty(Uses(game, conduit));
        game.Emit(new EnergyChanged(P0, 1));
        Activate(game, conduit);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, 7), (In(game, one), In(game, two), game.P0().Hand.Count));
    }

    [Fact]
    public void Behemoth_turns_them_round()
    {
        var game = Start();
        Put(game, Cards.Named("Inversion Behemoth"), P0);
        var (one, two) = (Put(game, Creature("One", 1, 4), P1), Put(game, Creature("Two", 0, 3), P1));
        Begin(game, Step.BeginCombat);
        Assert.Equal((4, 1, 3), (Power(game, one), Traits(game, one).Toughness, Power(game, two) + Traits(game, two).Toughness));
    }

    [Fact]
    public void Safeguard_shares_the_counter()
    {
        var game = Start();
        var (bearer, other, theirs) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        game.Emit(new CountersChanged(bearer, "flying", 1));
        Spell(game, "Contractual Safeguard", (Color.White, 3));
        Assert.Equal((1, 1, 0), (Counters(game, bearer, "flying"), Counters(game, other, "flying"), Counters(game, theirs, "flying")));
    }

    [Fact]
    public void Spelljacker_casts_what_it_took()
    {
        var game = Start();
        var jacker = Put(game, Cards.Named("Smirking Spelljacker"), P0);
        Attack(game, jacker);
        var angel = Put(game, Cards.Named("Serra Angel"), P1, Zone.Exile);
        Link(game, jacker, angel);
        Attack(game, jacker);
        Assert.Equal((Zone.Battlefield, P0), (In(game, angel), game.State.Object(angel).Controller));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    public void Lanius_takes_a_tenth(int creatures, int taken)
    {
        var game = Start();
        for (var i = 0; i < creatures; i++)
            Put(game, Bear, P1);
        Enter(game, "Legate Lanius, Caesar's Ace");
        Assert.Equal(creatures - taken, game.BattlefieldOf(1).Count());
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public void Venser_rewards_the_uncast(bool cast, int counters)
    {
        var game = Start();
        Put(game, Cards.Named("Venser, Visionary Traveler"), P0);
        var bear = Put(game, Bear, P0, cast ? Zone.Hand : Zone.Graveyard);
        if (cast)
        {
            Mana(game, (Color.Green, 2));
            Cast(game, bear);
        }
        else
            game.MoveToZone(bear, Zone.Battlefield, P0);
        Assert.Equal(counters, Counters(game, bear));
        var foe = Put(game, Bear, P1, Zone.Graveyard);
        game.MoveToZone(foe, Zone.Battlefield, P1);
        Assert.Equal(0, Counters(game, foe));
    }

    [Fact]
    public void Coin_counts_artifact_mana()
    {
        var game = Start();
        Put(game, Cards.Named("Coin of Mastery"), P0);
        var ring = Put(game, Cards.Named("Sol Ring"), P0);
        var golem = Put(game, Rock("Golem", 3, "Creature"), P0, Zone.Hand);
        Mana(game, (Color.Green, 1));
        Cast(game, golem);
        Assert.True(game.State.Object(ring).Tapped);
        Assert.Equal(2, Counters(game, golem));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]
    public void Mastery_unmasks_for_the_mighty(int power, bool turned)
    {
        var game = Start();
        Put(game, Cards.Named("Ugin's Mastery"), P0);
        var hidden = Put(game, Cards.Named("Serra Angel"), P0);
        game.Emit(new TurnedFace(hidden, true));
        Attack(game, Put(game, Creature("Mighty", power, 4), P0));
        Assert.Equal(!turned, game.State.Object(hidden).FaceDown);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Imoen_needs_the_initiative(bool initiative, int cards)
    {
        var game = Start();
        Put(game, Cards.Named("Imoen, Mystic Trickster"), P0);
        if (initiative)
            game.Emit(new TookInitiative(P0));
        Settle(game);
        var hand = game.P0().Hand.Count;
        Begin(game, Step.End);
        Assert.Equal(hand + cards, game.P0().Hand.Count);
    }
}
