using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Override 985: Kianne's flash permissions by the parity of its power, Lily Bowen's counter doubling up to power 16 and cash-in
/// beyond, Ginger's gingerbrute each upkeep while you're the monarch, and Wumpus Aberration's gift to the opponent unless {c} was
/// spent to cast it.
/// </summary>
public sealed class OnsetConditionalTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(bool yes = true, int seed = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(yes), new PassiveAgent(), seed);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;


    static Game OpponentsTurn(Game game)
    {
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P0));
        return game;
    }

    [Fact]
    public void Kianne_lets_noncreature_spells_flash_at_even_power_and_creature_spells_at_odd()
    {
        var game = Started();
        Lands(game, "Island", 3);
        var kianne = Put(game, Cards.Named("Kianne, Corrupted Memory"), 0);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        Lands(game, "Forest", 2);
        OpponentsTurn(game);

        Assert.True(CanCast(game, divination));
        Assert.False(CanCast(game, bears));

        game.Emit(new CountersChanged(kianne, "+1/+1", 1));
        Assert.False(CanCast(game, divination));
        Assert.True(CanCast(game, bears));
    }

    [Theory]
    [InlineData(3, 6, 0)]
    [InlineData(20, 1, 19)]
    public void Lily_bowen_doubles_her_counters_up_to_power_16_and_cashes_them_in_beyond(int counters, int after, int gained)
    {
        var game = Started();
        var lily = Put(game, Cards.Named("Lily Bowen, Raging Grandma"), 0);
        Settle(game);
        game.Emit(new CountersChanged(lily, "+1/+1", counters - game.State.Object(lily).CountersOf("+1/+1")));
        var life = game.State.Player(P0).Life;

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(after, game.State.Object(lily).CountersOf("+1/+1"));
        Assert.Equal(life + gained, game.State.Player(P0).Life);
    }

    [Fact]
    public void Ginger_makes_a_gingerbrute_each_upkeep_while_you_are_the_monarch()
    {
        var game = Started();
        Put(game, Cards.Named("Ginger, Queen of Sweets"), 0);
        Settle(game);

        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        var brute = Assert.Single(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
        var traits = Characteristics.Of(game.State, brute);
        Assert.True(traits.HasKeyword("Haste"));
        Assert.Contains("Food", traits.Subtypes);
        Assert.Equal((1, 1), (traits.Power, traits.Toughness));

        game.Emit(new BecameMonarch(P1));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
    }

    [Theory]
    [InlineData("Forest", true)]
    [InlineData("Wastes", false)]
    public void Wumpus_aberration_lets_the_opponent_put_a_creature_in_unless_colorless_mana_paid(string land, bool offered)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Lands(game, "Forest", 1);
        for (var i = 0; i < 3; i++)
            Put(game, land == "Wastes" ? Cards.Named("Wastes") : Cards.Basic(land), 0);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), 1, Zone.Hand);
        var wumpus = Put(game, Cards.Named("Wumpus Aberration"), 0, Zone.Hand);

        Cast(game, wumpus);

        Assert.Equal(Zone.Battlefield, Where(game, wumpus));
        Assert.Equal(offered ? Zone.Battlefield : Zone.Hand, Where(game, theirs));
        if (offered)
            Assert.Equal(P1, game.State.Object(theirs).Controller);
    }
}
