using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and twenty-six (override batch 612): The Argent Etchings, Elesh Norn's back face - chapter I incubates 2
/// five times and transforms your incubators; chapter III destroys the other permanents that aren't artifacts, lands or Phyrexians, then
/// exiles the saga and returns it front face up.
/// </summary>
public sealed class EngineRoundSevenHundredTwentySixTests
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

    static (Game Game, ObjectId Saga) Etchings()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var saga = Put(game, Cards.Named("Elesh Norn // The Argent Etchings"), 0);
        Settle(game);
        game.Emit(new Transformed(saga));
        return (game, saga);
    }

    [Fact]
    public void ChapterOneMakesFivePhyrexians()
    {
        var (game, saga) = Etchings();
        game.Emit(new CountersChanged(saga, "lore", 1, P0));
        Settle(game);

        var tokens = game.State.Battlefield.Where(x => x.Controller == P0 && x.IsToken).ToList();
        Assert.Equal(5, tokens.Count);
        Assert.All(tokens, x =>
        {
            var traits = Characteristics.Of(game.State, x);
            Assert.True(traits.IsCreature);
            Assert.Contains("Phyrexian", traits.Subtypes);
            Assert.Equal(2, traits.Power);
        });
    }

    [Fact]
    public void ChapterThreePurgesAndReturnsEleshNorn()
    {
        var (game, saga) = Etchings();
        game.Emit(new CountersChanged(saga, "lore", 2, P0));
        Settle(game);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1);
        var myBear = Put(game, Creature("Cub", "{1}{G}", 2, 2, "Bear"), 0);
        var horror = Put(game, Creature("Horror", "{1}{B}", 2, 2, "Phyrexian", "Horror"), 1);
        var rock = Put(game, Cards.Named("Sol Ring"), 1);
        var forest = Put(game, Cards.Basic("Forest"), 1);
        Settle(game);

        game.Emit(new CountersChanged(saga, "lore", 1, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(myBear).Zone);
        foreach (var kept in new[] { horror, rock, forest })
            Assert.Equal(Zone.Battlefield, game.State.Object(kept).Zone);
        var norn = Assert.Single(game.State.Battlefield, x => x.Card.Name.StartsWith("Elesh Norn"));
        Assert.False(norn.Transformed);
        Assert.True(Characteristics.Of(game.State, norn).IsCreature);
    }
}
