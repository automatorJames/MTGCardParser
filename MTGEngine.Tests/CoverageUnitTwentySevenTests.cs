using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 27: what is exiled and played, cloaked or handed back, and a choice between two piles.</summary>
public sealed class CoverageUnitTwentySevenTests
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

    [Fact]
    public void Unexplained_absence_cloaks_for_each_controller()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Cards.Named("Hill Giant"), P1));
        var (top, other) = (Deck(game, P0, "Forest")[0], Deck(game, P1, "Forest")[0]);
        Spell(game, "Unexplained Absence", (Color.White, 4));
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, mine), In(game, theirs)));
        Assert.Equal((P0, P1, true, true), (game.State.Object(top).Controller, game.State.Object(other).Controller, game.State.Object(top).FaceDown, game.State.Object(other).FaceDown));
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, 2), (In(game, top), In(game, other), Traits(game, other).Power));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Disorienting_choice_is_the_permanent_or_a_land(bool gives)
    {
        var game = Start(second: new Eager(yes: gives));
        var ring = Put(game, Cards.Named("Sol Ring"), P1);
        var land = Deck(game, P0, "Forest")[0];
        Spell(game, "Disorienting Choice", (Color.Green, 4));
        Assert.Equal((gives ? Zone.Exile : Zone.Battlefield, gives ? Zone.Library : Zone.Battlefield), (In(game, ring), In(game, land)));
        if (!gives)
            Assert.True(game.State.Object(land).Tapped);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Ensnared_by_the_mara_casts_or_burns(int option)
    {
        var game = Start(second: new Eager(option: option));
        var cards = Deck(game, P1, "Forest", "Hill Giant", "Grizzly Bears", "Sol Ring", "Serra Angel");
        Spell(game, "Ensnared by the Mara", (Color.Red, 4));
        if (option == 0)
        {
            Assert.Equal((Zone.Exile, Zone.Battlefield, Zone.Library, 20), (In(game, cards[0]), In(game, cards[1]), In(game, cards[2]), game.P1().Life));
            Assert.Equal(P0, game.State.Object(cards[1]).Controller);
        }
        else
        {
            Assert.All(cards[..4], x => Assert.Equal(Zone.Exile, In(game, x)));
            Assert.Equal((Zone.Library, 20 - 7), (In(game, cards[4]), game.P1().Life));
        }
    }

    [Fact]
    public void Predators_hour_takes_a_card_with_each_hit()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var stolen = Deck(game, P1, "Serra Angel")[0];
        Spell(game, "Predators' Hour", (Color.Black, 2));
        var late = Put(game, Bear, P0);
        Assert.Equal((true, false), (Traits(game, bear).HasKeyword("Menace"), Traits(game, late).HasKeyword("Menace")));
        game.DealDamage(bear, TargetRef.Of(P1), 2, true);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, stolen));
        Assert.True(Playable(game, stolen));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.False(Traits(game, bear).HasKeyword("Menace"));
        // For as long as it remains exiled, not this turn alone.
        Assert.True(Playable(game, stolen));
    }

    [Fact]
    public void Change_of_plans_connives_then_phases_out()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        EmptyHand(game, P0);
        Deck(game, P0, "Lightning Bolt");
        Spell(game, "Change of Plans", (Color.Blue, 3));
        Assert.Equal((1, true), (Counters(game, bear), game.State.Object(bear).PhasedOut));
    }

    [Fact]
    public void Hew_the_entwood_builds_from_what_it_reveals()
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), P0);
        var cards = Deck(game, P0, "Sol Ring", "Mountain", "Hill Giant", "Bonesplitter");
        Spell(game, "Hew the Entwood", (Color.Red, 5));
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, Zone.Library, Zone.Library), (In(game, cards[0]), In(game, cards[1]), In(game, cards[2]), In(game, cards[3])));
        Assert.Equal((false, true), (game.State.Object(cards[0]).Tapped, game.State.Object(cards[1]).Tapped));
        Assert.Equal((cards[3], cards[2]), (game.P0().Library[0], game.P0().Library[^1]));
    }

    [Fact]
    public void Glimpse_the_impossible_makes_spawn_of_the_unplayed()
    {
        var game = Start();
        var cards = Deck(game, P0, "Hill Giant", "Grizzly Bears", "Serra Angel");
        Spell(game, "Glimpse the Impossible", (Color.Red, 3));
        Assert.True(Playable(game, cards[0]));
        game.MoveToZone(cards[0], Zone.Battlefield, P0);
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, Zone.Graveyard), (In(game, cards[0]), In(game, cards[1]), In(game, cards[2])));
        Assert.Equal(2, Tokens(game, 0).Count);
        Assert.All(Tokens(game, 0), x => Assert.Contains("Spawn", Characteristics.Of(game.State, x).Subtypes));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Abstract_performance_leaves_the_other_pile(int option)
    {
        var game = Start(second: new Eager(option: option));
        var cards = Deck(game, P0, "Forest", "Forest", "Forest", "Sol Ring", "Mountain", "Mountain", "Mountain", "Bonesplitter");
        Spell(game, "Abstract Performance", (Color.Blue, 6));
        var (gone, kept) = option == 0 ? (cards[..4], cards[4..]) : (cards[4..], cards[..4]);
        Assert.All(gone, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        Assert.All(kept[..3], x => Assert.Equal(Zone.Hand, In(game, x)));
        Assert.Equal(Zone.Battlefield, In(game, kept[3]));
    }

    [Fact]
    public void Auton_soldier_is_an_artifact_and_no_legend()
    {
        var game = Start();
        var hans = Put(game, Cards.Named("Hans Eriksson"), P1);
        var auton = Enter(game, "Auton Soldier");
        var traits = Traits(game, auton);
        Assert.Equal((true, true, true, false, true), (traits.Subtypes.Contains("Scout"), traits.Types.Contains("Artifact"), traits.IsCreature, traits.Supertypes.Contains("Legendary"), traits.HasKeyword("Myriad")));
        Assert.Contains("Legendary", Traits(game, hans).Supertypes);
    }

    [Theory]
    [InlineData("Hill Giant")]
    [InlineData("Lightning Bolt")]
    public void Strago_sketches_the_opponents_card(string name)
    {
        var game = Start();
        var strago = Put(game, Cards.Named("Strago and Relm"), P0);
        var cards = Deck(game, P1, "Forest", "Sol Ring", name);
        Use(game, strago, (Color.Red, 3));
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, cards[0]), In(game, cards[1])));
        if (name == "Lightning Bolt")
        {
            Assert.Equal(Zone.Graveyard, In(game, cards[2]));
            return;
        }
        Assert.Equal((Zone.Battlefield, P0, true), (In(game, cards[2]), game.State.Object(cards[2]).Controller, Traits(game, cards[2]).HasKeyword("Haste")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, cards[2]));
    }

    [Fact]
    public void Wire_surgeons_gives_artifact_creatures_encore()
    {
        var game = Start();
        Put(game, Cards.Named("Wire Surgeons"), P0);
        var (myr, bear) = (Put(game, Cards.Named("Ornithopter"), P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        Mana(game, (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        var acts = game.LegalActions(P0).OfType<ActivateAbility>().ToList();
        Assert.DoesNotContain(acts, x => x.Source == bear);
        game.Take(Assert.Single(acts, x => x.Source == myr), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, myr));
        var token = Assert.Single(Tokens(game, 0));
        Assert.True(Characteristics.Of(game.State, token).HasKeyword("Haste"));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game, 0));
    }
}
