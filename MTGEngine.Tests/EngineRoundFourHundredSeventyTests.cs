using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and seventy (override batch 359): Transmute Artifact - sacrifice an artifact, search for an artifact card; it
/// enters if its mana value is no greater, else only if you pay the difference, and otherwise goes to the graveyard.
/// </summary>
public sealed class EngineRoundFourHundredSeventyTests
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

    static CardDefinition Artifact(string name, string cost)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Artifact"], [], null, null, null, [], [], []);
    }

    sealed class Transmuter(bool pays) : IDecisionMaker
    {
        public ObjectId Sacrifice, Want;
        public int Asked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Sacrifice)):
                    return DecisionResponse.Of([TargetRef.Of(Sacrifice)]);
                case ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Want)):
                    return DecisionResponse.Of([TargetRef.Of(Want)]);
                case YesNo:
                    Asked++;
                    return new DecisionResponse(Yes: pays);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Transmuter You) Transmute(string sacrificed, string found, bool pays = true)
    {
        var you = new Transmuter(pays);
        var game = Started(you, new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        you.Sacrifice = Put(game, Artifact("Old", sacrificed), 0);
        you.Want = Put(game, Artifact("New", found), 0, Zone.Library);
        var transmute = Put(game, Cards.Named("Transmute Artifact"), 0, Zone.Hand);
        Settle(game);
        Cast(game, transmute);
        return (game, you);
    }

    [Fact]
    public void ACheaperOneEntersFree()
    {
        var (game, you) = Transmute("{3}", "{2}");

        Assert.Equal(Zone.Graveyard, game.State.Object(you.Sacrifice).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(you.Want).Zone);
        Assert.Equal(0, you.Asked);
    }

    [Fact]
    public void ADearerOneEntersForTheDifference()
    {
        var (game, you) = Transmute("{1}", "{3}");

        Assert.Equal(Zone.Battlefield, game.State.Object(you.Want).Zone);
        Assert.Equal(1, you.Asked);
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Island"), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void UnpaidItGoesToTheGraveyard()
    {
        var (game, you) = Transmute("{1}", "{3}", pays: false);

        Assert.Equal(Zone.Graveyard, game.State.Object(you.Want).Zone);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name == "Island" && !x.Tapped));
    }
}
