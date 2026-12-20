using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "You may put an artifact card from your hand or graveyard onto the battlefield" (Dakkon, Shadow Slayer; Dread Tiller's land,
/// Riveteers Confluence): the card's zone lowers to "Hand/Graveyard", and a card in either zone can be the one put.
/// </summary>
public sealed class HandOrGraveyardTests
{
    static readonly PlayerId P0 = new(0);

    sealed class PickingAgent(Func<ObjectId, bool> pick) : IDecisionMaker
    {
        public List<ObjectId> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    Offered.AddRange(targets.Candidates.Where(x => x.IsObject).Select(x => x.Object.Value));
                    return DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && pick(x.Object.Value)).Take(1));
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseOne:
                    return new DecisionResponse(0);
                default:
                    return decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void A_card_from_either_zone_can_be_put_onto_the_battlefield(Zone from)
    {
        var dakkon = Cards.Named("Dakkon, Shadow Slayer");
        var minus6 = dakkon.Abilities.OfType<LoyaltyAbility>().Single(x => x.Change is Fixed { Value: -6 });
        ObjectId wanted = default;
        var agent = new PickingAgent(id => id == wanted);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), agent, new PassiveAgent(), 0);
        var inHand = Put(game, Cards.Named("Ornithopter"), Zone.Hand);
        var inGraveyard = Put(game, Cards.Named("Ornithopter"), Zone.Graveyard);
        wanted = from == Zone.Hand ? inHand : inGraveyard;

        Interpreter.Execute(minus6.Effect, new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        Assert.Equal(Zone.Battlefield, game.State.Object(wanted).Zone);
        Assert.Contains(inHand, agent.Offered);
        Assert.Contains(inGraveyard, agent.Offered);
    }
}
