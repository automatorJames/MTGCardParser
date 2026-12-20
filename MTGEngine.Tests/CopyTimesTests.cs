using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Exile target instant or sorcery card from a graveyard. Copy that card three times. You may cast the copies without paying
/// their mana costs" (Mnemonic Deluge): three copies, each cast.
/// </summary>
public sealed class CopyTimesTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class AimsAtOpponent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => !x.IsObject ? x.Player == P1 : state.Object(x.Object.Value)?.Zone == Zone.Graveyard).Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Mnemonic_deluge_casts_three_copies()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
        var game = GameExtensions.Started(deck, deck, new AimsAtOpponent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        for (var n = 0; n < 9; n++)
            Put(Cards.Basic("Island"), Zone.Battlefield);
        var bolt = Put(Cards.Named("Lightning Bolt"), Zone.Graveyard);
        var deluge = Put(Cards.Named("Mnemonic Deluge"), Zone.Hand);
        var life = game.State.Player(P1).Life;

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == deluge), P0);
        for (var guard = 0; guard < 20 && game.State.Stack.Count > 0; guard++)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        Assert.Equal(life - 9, game.State.Player(P1).Life);
        Assert.Equal(Zone.Exile, game.State.Object(deluge).Zone);
    }
}
