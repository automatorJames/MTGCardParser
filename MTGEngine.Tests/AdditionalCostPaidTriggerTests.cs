namespace MTGEngine.Tests;

/// <summary>
/// Katara, Seeking Revenge: "as an additional cost to cast this spell, you may waterbend {2}" and "when katara enters, draw a
/// card, then discard a card unless her additional cost was paid": the creature remembers how it was cast.
/// </summary>
public sealed class AdditionalCostPaidTriggerTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Answers(bool pay) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: pay),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void Katara_loots_unless_her_waterbend_was_paid(bool waterbend, int handAfter)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
        var game = GameExtensions.Started(deck, deck, new Answers(waterbend), new Answers(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        for (var n = 0; n < 6; n++)
            Put(Cards.Basic("Island"), Zone.Battlefield);
        int InHand() => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);
        var handBefore = InHand();
        Put(Cards.Vanilla("Spare", "{1}{U}", 1, 1), Zone.Hand);
        Put(Cards.Vanilla("Spare", "{1}{U}", 1, 1), Zone.Hand);
        var katara = Put(Cards.Named("Katara, Seeking Revenge"), Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == katara), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(Zone.Battlefield, game.State.Object(katara).Zone);
        Assert.Equal(waterbend ? 6 : 4, game.State.Battlefield.Count(x => x.Controller == P0 && x.Tapped));
        Assert.Equal(handBefore + handAfter, InHand());
    }
}
