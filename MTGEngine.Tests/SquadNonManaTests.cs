using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Squad paid with something other than mana: "squad—exile four cards from your graveyard" (Ruthless Radrat) and
/// "squad—{1}, discard a card" (Thrill-Kill Disciple), offered again only while that many payments together can be made.
/// </summary>
public sealed class SquadNonManaTests
{
    static readonly PlayerId P0 = new(0);

    /// <summary>Pays squad whenever asked, and exiles or discards the first cards offered.</summary>
    sealed class PaysSquad : IDecisionMaker
    {
        public int Asked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case YesNo { Prompt: var prompt } when prompt.StartsWith("Pay squad", StringComparison.Ordinal):
                    Asked++;
                    return new DecisionResponse(Yes: true);
                case YesNo:
                    return new DecisionResponse(Yes: false);
                case ChooseTargets { Candidates: var candidates, Min: var min }:
                    return new DecisionResponse(Targets: [.. candidates.Take(Math.Max(min, 1))]);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, PaysSquad Agent, Func<CardDefinition, Zone, ObjectId> Put) Started(string land)
    {
        var agent = new PaysSquad();
        var deck = Cards.DeckOf("A", (Cards.Basic(land), 30));
        var game = GameExtensions.Started(deck, deck, agent, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        return (game, agent, Put);
    }

    static void CastAndResolve(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void Radrat_exiles_four_cards_for_each_squad_payment()
    {
        var (game, agent, put) = Started("Swamp");
        for (var n = 0; n < 3; n++)
            put(Cards.Basic("Swamp"), Zone.Battlefield);
        // Nine cards: enough for two payments (eight), not three.
        for (var n = 0; n < 9; n++)
            put(Cards.Vanilla("Fallen", "{1}{B}", 1, 1), Zone.Graveyard);
        var radrat = put(Cards.Named("Ruthless Radrat"), Zone.Hand);

        CastAndResolve(game, radrat);

        Assert.Equal(2, agent.Asked);
        Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Graveyard && x.Owner == P0);
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Card.Name == "Ruthless Radrat"));
    }

    [Fact]
    public void Thrill_kill_disciple_pays_one_and_discards_a_card_per_squad()
    {
        var (game, agent, put) = Started("Mountain");
        for (var n = 0; n < 5; n++)
            put(Cards.Basic("Mountain"), Zone.Battlefield);
        var handBefore = game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);
        put(Cards.Vanilla("Spare", "{1}{R}", 1, 1), Zone.Hand);
        put(Cards.Vanilla("Spare", "{1}{R}", 1, 1), Zone.Hand);
        var disciple = put(Cards.Named("Thrill-Kill Disciple"), Zone.Hand);

        CastAndResolve(game, disciple);

        // Five mana: {2}{R} and two squad payments of {1}, each with a discard.
        Assert.Equal(2, agent.Asked);
        Assert.Equal(handBefore, game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0));
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Card.Name == "Thrill-Kill Disciple"));
    }
}
