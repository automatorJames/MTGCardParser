using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirty-nine (override batch 625): Guardian Angel - prevent the next X damage to any target, then an
/// until-end-of-turn emblem "{1}: prevent the next 1 damage to that permanent or player", the reference fixed to the spell's target as
/// the emblem is made (PinnedTargets, a player or an object).
/// </summary>
public sealed class EngineRoundSevenHundredThirtyNineTests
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

    /// <summary>The eager agent, but choosing an object as a lone target where it can.</summary>
    sealed class ObjectTargeting : IDecisionMaker
    {
        readonly EagerAgent _eager = new(yesNo: _ => true);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets { Max: 1 } targets && targets.Candidates.FirstOrDefault(x => x.IsObject) is { Object: not null } first
                ? DecisionResponse.Of([first])
                : _eager.Decide(state, decision);
    }

    static (Game Game, ObjectId Emblem, TargetRef Target) Angel(bool creature)
    {
        var game = Started(creature ? new ObjectTargeting() : new EagerAgent(yesNo: _ => true), new PassiveAgent());
        if (creature)
            Put(game, Creature("Ward", "{1}{W}", 2, 2, "Soldier"), 0);
        var angel = Put(game, Cards.Named("Guardian Angel"), 0, Zone.Hand);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), 0);
        Settle(game);
        Cast(game, angel);
        Settle(game);
        var shield = Assert.Single(game.State.ShieldList);
        var emblem = game.State.Objects.Values.Single(x => x.Zone == Zone.Command && x.Controller == P0).Id;
        return (game, emblem, Assert.Single(shield.To));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EachPaymentShieldsTheSameTargetAgain(bool creature)
    {
        var (game, emblem, target) = Angel(creature);
        Assert.Equal(creature, target.IsObject);
        Assert.Equal(3, game.State.ShieldList[0].Remaining);
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Plains"), 0);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == emblem), P0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == emblem), P0);
        Settle(game);

        Assert.Equal(3, game.State.ShieldList.Count);
        Assert.All(game.State.ShieldList.Skip(1), x => Assert.Equal([target], x.To));
        Assert.All(game.State.ShieldList.Skip(1), x => Assert.Equal(1, x.Remaining));
    }

    [Fact]
    public void NotWithoutTheMana()
    {
        var (game, emblem, _) = Angel(creature: false);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == emblem);
    }
}
