using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Reverse the Polarity's modes "• counter all other spells." and "• switch each creature's power and toughness until end of turn.":
/// the switch turns every creature's stats around for the turn.
/// </summary>
public sealed class ModalSwitchTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class PicksSwitch : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne { Options: var options } => new DecisionResponse(Index: Math.Max(0, options.FindIndex(x => x.Contains("switch", StringComparison.OrdinalIgnoreCase)))),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Reverse_the_polarity_switches_each_creature()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
        var game = GameExtensions.Started(deck, deck, new PicksSwitch(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
            return id;
        }
        for (var n = 0; n < 3; n++)
            Put(Cards.Basic("Island"), P0, Zone.Battlefield);
        var wall = Put(Cards.Vanilla("Wall", "{1}{W}", 1, 4), P0, Zone.Battlefield);
        var theirs = Put(Cards.Vanilla("Brute", "{1}{R}", 3, 2), P1, Zone.Battlefield);
        var spell = Put(Cards.Named("Reverse the Polarity"), P0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        var w = Characteristics.Of(game.State, game.State.Object(wall));
        Assert.Equal((4, 1), (w.Power, w.Toughness));
        var t = Characteristics.Of(game.State, game.State.Object(theirs));
        Assert.Equal((2, 3), (t.Power, t.Toughness));
    }
}
