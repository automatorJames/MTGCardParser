using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and fifty-five (override batch 443): The Irencrag - once a legendary creature of yours enters, it may become a
/// legendary Equipment with equip {3} and "equipped creature gets +3/+3", having lost its mana ability.
/// </summary>
public sealed class EngineRoundFiveHundredFiftyFiveTests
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

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    static CardDefinition Legend(string name)
    {
        var mana = ManaCost.Parse("{2}{W}");
        return new(name, mana, ["Legendary"], ["Creature"], ["Human"], 2, 2, null, [], [], [.. mana.Colored.Keys]);
    }

    [Fact]
    public void ALegendMakesItEverflame()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var crag = Put(game, Cards.Named("The Irencrag"), 0);
        Settle(game);
        var legend = Put(game, Legend("Hero"), 0);
        Settle(game);

        var traits = Characteristics.Of(game.State, game.State.Object(crag));
        Assert.Contains("Equipment", traits.Subtypes);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == crag);
        game.Emit(new ManaAdded(P0, Color.White, 3));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == crag), P0);
        Settle(game);

        Assert.Equal(legend, game.State.Object(crag).AttachedTo);
        Assert.Equal(5, Characteristics.Of(game.State, game.State.Object(legend)).Power);
    }

    [Fact]
    public void NotForAnOrdinaryCreature()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var crag = Put(game, Cards.Named("The Irencrag"), 0);
        Settle(game);
        Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Settle(game);

        Assert.DoesNotContain("Equipment", Characteristics.Of(game.State, game.State.Object(crag)).Subtypes);
    }
}
