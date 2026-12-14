using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and seventy-three: more 400.7 probes. "Exile target creature until this leaves the battlefield"
/// with the source already gone as the ability resolves exiles nothing (610.3c); the source leaving later returns the card, under
/// its owner's control; a card that left exile some other way isn't returned again.
/// </summary>
public sealed class EngineRoundSevenHundredSeventyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static ObjectId Bear(Game game, int player) => Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), player);

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    static ObjectId OnBattlefield(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    static (Game Game, ObjectId Priest, ObjectId Bear) PriestEntering()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Plains", "Plains", "Plains");
        var bear = Bear(game, 1);
        var priest = Put(game, Cards.Named("Banisher Priest"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == priest), P0);
        game.ResolveStack(limit: 1);
        game.CheckStateAndTriggers();
        return (game, priest, bear);
    }

    [Fact]
    public void BanisherPriestGoneBeforeItsTriggerExilesNothing()
    {
        var (game, priest, bear) = PriestEntering();
        Assert.Single(game.State.Stack);

        game.MoveToZone(priest, Zone.Graveyard, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Fact]
    public void BanisherPriestLeavingReturnsTheCardToItsOwner()
    {
        var (game, priest, bear) = PriestEntering();
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);

        game.MoveToZone(priest, Zone.Graveyard, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void ACardThatLeftExileIsntReturnedWhenTheRingLeaves()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Plains", "Plains", "Plains");
        var bear = Bear(game, 1);
        var ring = Put(game, Cards.Named("Oblivion Ring"), 0, Zone.Hand);
        Settle(game);
        Cast(game, ring);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        game.MoveToZone(bear, Zone.Graveyard, P1);
        Settle(game);

        game.MoveToZone(ring, Zone.Hand, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }
}
