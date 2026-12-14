using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eighty-six: copy effects (layer 1). "You may have this creature enter as a copy of any creature"
/// is how the creature enters (614.1c), but the copy was recorded just after it entered, so what triggers on its entering saw a Clone
/// — a Clone of Kitchen Finks gained no life. Triggers on an entering now see the object as the copy it entered as. Probes also
/// confirm a copy takes neither counters nor pumps, a clone of a clone is what the first copied, a copied legend meets the legend
/// rule, and Spark Double copies one without being legendary.
/// </summary>
public sealed class EngineRoundSevenHundredEightySixTests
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

    static Game Fresh() => Started(new EagerAgent(), new PassiveAgent());

    static ObjectId CloneIn(Game game, string name = "Clone")
    {
        Lands(game, "Island", "Island", "Island", "Island", "Island");
        var clone = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        Cast(game, clone);
        return clone;
    }

    [Fact]
    public void CloneCopiesNeitherCountersNorPumps()
    {
        var game = Fresh();
        var bear = Bear(game, 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(bear, 3, 3, [], game.State.Turn)));
        var clone = CloneIn(game);
        Assert.Equal("Bear", game.State.Object(clone).Card.Name);
        Assert.Equal((2, 2), Stats(game, clone));
    }

    [Fact]
    public void CloneOfKitchenFinksGainsTwoLife()
    {
        var game = Fresh();
        Put(game, Cards.Named("Kitchen Finks"), 1);
        CloneIn(game);
        Assert.Equal(22, game.State.Player(P0).Life);
    }

    [Fact]
    public void ACloneOfACloneIsWhatTheFirstCopied()
    {
        var game = Fresh();
        Bear(game, 1);
        var first = CloneIn(game);
        Lands(game, "Island", "Island", "Island", "Island");
        var second = Put(game, Cards.Named("Clone"), 0, Zone.Hand);
        Settle(game);
        Cast(game, second);
        Assert.Equal("Bear", game.State.Object(second).Card.Name);
        Assert.Equal((2, 2), Stats(game, second));
    }

    [Fact]
    public void ACopiedLegendMeetsTheLegendRule()
    {
        var game = Fresh();
        Put(game, Cards.Named("Thalia, Guardian of Thraben"), 0);
        CloneIn(game);
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Thalia, Guardian of Thraben");
    }

    [Fact]
    public void SparkDoubleCopiesALegendWithoutBeingLegendary()
    {
        var game = Fresh();
        var thalia = Put(game, Cards.Named("Thalia, Guardian of Thraben"), 0);
        var spark = CloneIn(game, "Spark Double");
        Assert.Equal(Zone.Battlefield, game.State.Object(thalia).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(spark).Zone);
        Assert.Equal((3, 2), Stats(game, spark));
    }
}
