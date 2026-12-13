using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and fourteen (override batch 502): Scheming Fence - the chosen permanent's activated abilities, paid with
/// mana of any color.
/// </summary>
public sealed class EngineRoundSixHundredFourteenTests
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

    static (Game Game, ObjectId Fence, ObjectId Dragon) Ready()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var dragon = Put(game, Cards.Named("Shivan Dragon"), 1);
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Island"), 0);
        // Left for the dragon's ability: no red mana here.
        Put(game, Cards.Basic("Plains"), 0);
        var fence = Put(game, Cards.Named("Scheming Fence"), 0, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == fence), P0);
        Settle(game);
        return (game, fence, dragon);
    }

    [Fact]
    public void TheFenceFiresTheDragonsBreathWithAnyMana()
    {
        var (game, fence, dragon) = Ready();
        Assert.Equal(Zone.Battlefield, game.State.Object(fence).Zone);
        var power = Characteristics.Of(game.State, game.State.Object(fence)).Power;

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == fence), P0);
        Settle(game);

        Assert.Equal(power + 1, Characteristics.Of(game.State, game.State.Object(fence)).Power);
        // The dragon's own can't be activated.
        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == dragon);
    }

    [Fact]
    public void WithoutAChoiceThereIsNothingToActivate()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var fence = Put(game, Cards.Named("Scheming Fence"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == fence);
    }
}
