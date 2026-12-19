using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandSeventeenTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Batch 1016: Tinker ({2}{u}) was paid with Grim Monolith ({c}{c}{c}, "doesn't untap during your untap step") beside
    // untapped Mountains: three mana it won't make again next turn, spent on two.
    [Theory]
    [InlineData(4, false)]
    [InlineData(0, true)]
    public void A_source_that_doesnt_untap_pays_last(int mountains, bool monolithPays)
    {
        var game = Start();
        var monolith = Put(game, Cards.Named("Grim Monolith"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        for (var i = 0; i < mountains; i++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse("{2}{U}"));
        Assert.NotNull(plan);
        // Negative case: with nothing else to pay, the Monolith does.
        Assert.Equal(monolithPays, plan.Any(x => x.Source.Id == monolith));
    }
}
