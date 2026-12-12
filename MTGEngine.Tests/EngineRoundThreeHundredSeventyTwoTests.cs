using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and seventy-two (override batch 261): Nicol Bolas, the Arisen's −12 - exile every card of the
/// target player's library but the bottom one.
/// </summary>
public sealed class EngineRoundThreeHundredSeventyTwoTests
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

    const string Bolas = "Nicol Bolas, the Ravager // Nicol Bolas, the Arisen";

    [Fact]
    public void TheUltimateLeavesOnlyTheBottomCard()
    {
        var game = Started();
        var bolas = Put(game, Cards.Named(Bolas), 0);
        game.Emit(new Transformed(bolas));
        game.Emit(new CountersChanged(bolas, "loyalty", 12 - game.State.Object(bolas).CountersOf("loyalty"), P0));
        var before = new[] { P0, P1 }.ToDictionary(p => p, p => game.State.Player(p).Library);
        Assert.All(before.Values, library => Assert.True(library.Count > 2));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == bolas).OrderBy(a => a.Index).Last(), P0);
        Settle(game);

        // One player is down to the card that was on the bottom; the other's library is untouched.
        var hit = Assert.Single(new[] { P0, P1 }, p => game.State.Player(p).Library.Count == 1);
        Assert.Equal(before[hit][^1], Assert.Single(game.State.Player(hit).Library));
        Assert.All(before[hit].SkipLast(1), card => Assert.Equal(Zone.Exile, game.State.Object(card).Zone));
        var other = hit == P0 ? P1 : P0;
        Assert.Equal(before[other], game.State.Player(other).Library);
    }

    [Fact]
    public void TheUltimateNeedsTwelveLoyalty()
    {
        var game = Started();
        var bolas = Put(game, Cards.Named(Bolas), 0);
        game.Emit(new Transformed(bolas));
        game.Emit(new CountersChanged(bolas, "loyalty", 11 - game.State.Object(bolas).CountersOf("loyalty"), P0));

        var abilities = game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == bolas).Select(a => a.Index).ToList();
        Assert.DoesNotContain(game.State.Object(bolas).Card.Abilities.Count - 1, abilities);
    }
}
