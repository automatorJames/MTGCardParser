using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and fifty (override batch 438): Pyxis of Pandemonium - its second ability puts every permanent card exiled with
/// it onto the battlefield under its owner's control; the rest stay exiled.
/// </summary>
public sealed class EngineRoundFiveHundredFiftyTests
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

    [Fact]
    public void ExiledPermanentCardsComeBackForTheirOwners()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var pyxis = Put(game, Cards.Named("Pyxis of Pandemonium"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Library);
        Settle(game);

        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == pyxis && x.Index == 0), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);

        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 1, Zone.Library);
        game.Emit(new Untapped(pyxis));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == pyxis && x.Index == 0), P0);
        Settle(game);
        game.Emit(new Untapped(pyxis));
        game.Emit(new ManaAdded(P0, Color.Red, 7));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == pyxis && x.Index == 1), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Assert.Equal(Zone.Battlefield, game.State.Object(ogre).Zone);
        Assert.Equal(P1, game.State.Object(ogre).Controller);
        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(pyxis).Zone);
    }
}
