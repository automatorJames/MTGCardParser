using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and thirty (override batch 319): Goddric, Cloaked Reveler - celebrating, a 4/4 flying Dragon with
/// "{R}: dragons you control get +1/+0 until end of turn".
/// </summary>
public sealed class EngineRoundFourHundredThirtyTests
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

    static (Game Game, ObjectId Goddric, ObjectId Whelp) Party(bool celebrating)
    {
        var game = Started();
        Put(game, Cards.Basic("Mountain"), 0);
        var goddric = Put(game, Cards.Named("Goddric, Cloaked Reveler"), 0);
        var whelp = celebrating ? Put(game, Creature("Whelp", "{1}{R}", 1, 1, "Dragon"), 0) : default;
        Settle(game);
        return (game, goddric, whelp);
    }

    [Fact]
    public void CelebratingItsAFourFourFlyingDragon()
    {
        var (game, goddric, _) = Party(celebrating: true);

        var traits = Characteristics.Of(game.State, game.State.Object(goddric));
        Assert.Contains("Dragon", traits.Subtypes);
        Assert.DoesNotContain("Human", traits.Subtypes);
        Assert.Equal((4, 4), Stats(game, goddric));
        Assert.Contains("Flying", traits.Keywords);
    }

    [Fact]
    public void ItsAbilityPumpsYourDragons()
    {
        var (game, goddric, whelp) = Party(celebrating: true);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(a => a.Source == goddric), P0);
        Settle(game);

        Assert.Equal((5, 4), Stats(game, goddric));
        Assert.Equal((2, 1), Stats(game, whelp));
    }

    [Fact]
    public void NotCelebratingItsItself()
    {
        var (game, goddric, _) = Party(celebrating: false);

        Assert.Equal((3, 3), Stats(game, goddric));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == goddric);
    }
}
