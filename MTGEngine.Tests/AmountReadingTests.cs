using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>Amounts read by the rules and not from overrides, where what is counted has to be found as the ability resolves.</summary>
public sealed class AmountReadingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseNumber asked => new DecisionResponse(Number: asked.Max),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, int owner = 0, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, new(owner), position: 0);
        game.Emit(new SummoningSicknessCleared(new(owner)));
        return id;
    }

    static CardDefinition Creature(string name, string subtype, int power) => Cards.Basic("Forest") with { Name = name, Types = ["Creature"], Subtypes = [subtype], Power = power, Toughness = power };

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Attack(Game game, params ObjectId[] creatures)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. creatures], creatures.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
    }

    static int Exiled(Game game) => game.State.Objects.Values.Count(x => x.Zone == Zone.Exile && x.Owner == P0);

    /// <summary>"Their total power" is that of every Wraith that attacks, and of nothing else.</summary>
    [Fact]
    public void Witch_king_exiles_as_many_as_the_attacking_wraiths_have_power()
    {
        var game = Start();
        var king = Put(game, Cards.Named("Witch-king, Sky Scourge"));
        var wraith = Put(game, Creature("Wraith", "Wraith", 2));
        var bear = Put(game, Creature("Bear", "Bear", 3));
        var power = Characteristics.Of(game.State, game.State.Object(king)).Power;
        Attack(game, king, wraith, bear);
        Assert.Equal(power + 2, Exiled(game));
    }

    [Fact]
    public void Shriekwood_devourer_untaps_as_many_as_the_greatest_power_that_attacks()
    {
        var game = Start();
        Put(game, Cards.Named("Shriekwood Devourer"));
        var small = Put(game, Creature("Bear", "Bear", 1));
        var large = Put(game, Creature("Ape", "Ape", 3));
        for (var i = 0; i < 5; i++)
            game.Emit(new Tapped(Put(game, Cards.Basic("Forest"))));
        Attack(game, small, large);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Types.Contains("Land") && x.Tapped));
    }

    /// <summary>The sacrificed creatures' power, and never Kylox itself.</summary>
    [Fact]
    public void Kylox_sacrifices_others_and_exiles_as_many_as_their_power()
    {
        var game = Start();
        var kylox = Put(game, Cards.Named("Kylox, Visionary Inventor"));
        Put(game, Creature("Bear", "Bear", 2));
        Put(game, Creature("Ape", "Ape", 3));
        Attack(game, kylox);
        Assert.Equal(Zone.Battlefield, game.State.Object(kylox).Zone);
        Assert.Equal(5, Exiled(game));
    }

    /// <summary>"Those creatures" and "them" after "whenever you attack with …" are the attackers that fit, which were nothing at all.</summary>
    [Theory]
    [InlineData("Vrestin, Menoptra Leader", "Insect")]
    [InlineData("Gideon, the Oathsworn", "Bear")]
    public void Attackers_of_the_kind_get_a_counter_each(string card, string subtype)
    {
        var game = Start();
        // (Vrestin is a 0/0 that enters with counters.)
        game.Emit(new CountersChanged(Put(game, Cards.Named(card)), "+1/+1", 1));
        Settle(game);
        var one = Put(game, Creature("One", subtype, 2));
        var two = Put(game, Creature("Two", subtype, 2));
        var home = Put(game, Creature("Home", subtype, 2));
        Attack(game, one, two);
        Assert.Equal((1, 1, 0), (Plus(game, one), Plus(game, two), Plus(game, home)));
    }

    static int Plus(Game game, ObjectId id) => game.State.Object(id).CountersOf("+1/+1");

    /// <summary>"You gain that much life" after "…, then discard that many cards" is the same trigger's.</summary>
    [Fact]
    public void Varina_gains_life_for_the_zombies_that_attacked()
    {
        var game = Start();
        Put(game, Cards.Named("Varina, Lich Queen"));
        var before = game.State.Player(P0).Life;
        Attack(game, Put(game, Creature("One", "Zombie", 2)), Put(game, Creature("Two", "Zombie", 2)));
        Assert.Equal(before + 2, game.State.Player(P0).Life);
    }
}
