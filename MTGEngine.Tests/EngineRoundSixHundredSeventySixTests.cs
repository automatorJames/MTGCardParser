using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and seventy-six (override batch 563): Glyph of Delusion - glyph counters equal to its power on a creature the
/// target wall blocked this turn, which then doesn't untap while it has one and loses one each upkeep of its controller.
/// </summary>
public sealed class EngineRoundSixHundredSeventySixTests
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

    // Takes the first candidate it is offered, recording the candidates of each target choice.
    sealed class Picker : IDecisionMaker
    {
        public List<List<TargetRef>> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    Offered.Add([.. targets.Candidates]);
                    return DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min)));
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    [Fact]
    public void TheBlockedCreatureGetsGlyphsAndStaysTapped()
    {
        var picker = new Picker();
        var game = Started(picker, new PassiveAgent());
        Put(game, Cards.Basic("Island"), 0);
        var glyph = Put(game, Cards.Named("Glyph of Delusion"), 0, Zone.Hand);
        var wall = Put(game, Creature("Stone Wall", "{1}{W}", 0, 4, "Wall"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        Put(game, Creature("Bystander", "{1}{R}", 2, 2), 1);
        Settle(game);
        game.Emit(new BlockersDeclared(P0, [(wall, ogre)]));
        game.Emit(new Tapped(ogre));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == glyph), P0);
        Settle(game);

        Assert.Equal([TargetRef.Of(ogre)], picker.Offered.Last());
        Assert.Equal(3, game.State.Object(ogre).CountersOf("glyph"));

        game.PlayTurn(P1);

        Assert.True(game.State.Object(ogre).Tapped);
        Assert.Equal(2, game.State.Object(ogre).CountersOf("glyph"));
    }

    [Fact]
    public void ACreatureTheWallDidntBlockIsNoTarget()
    {
        var picker = new Picker();
        var game = Started(picker, new PassiveAgent());
        Put(game, Cards.Basic("Island"), 0);
        var glyph = Put(game, Cards.Named("Glyph of Delusion"), 0, Zone.Hand);
        Put(game, Creature("Stone Wall", "{1}{W}", 0, 4, "Wall"), 0);
        Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        Settle(game);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == glyph);
    }
}
