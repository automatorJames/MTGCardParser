using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyFiveTests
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

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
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

    // Batch 1035: after a mulligan Search bottomed the second Turntimber Symbiosis (a land on its back, mana value 7 on its
    // front) from a two-land seven, kept one land and was stuck on it.
    [Fact]
    public void Mulligan_bottom_keeps_a_land_backed_double_faced_card()
    {
        var game = Start();
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        var hand = new[] { "Summoner's Pact", "Pact of Negation", "Thoughtseize", "Turntimber Symbiosis // Turntimber, Serpentine Wood",
            "Turntimber Symbiosis // Turntimber, Serpentine Wood", "Balustrade Spy", "Cabal Ritual" }.Select(n => Put(game, Cards.Named(n), P0, Zone.Hand)).ToList();
        var choice = new ChooseTargets(P0, "Put a card on the bottom", hand.Select(TargetRef.Of).ToImmutableList(), 1, 1);

        var bottom = Assert.Single(MTGEngine.Agents.Heuristics.Mulligans.Bottom(game.State, choice));

        Assert.False(game.State.Object(bottom.Object.Value).Card.Name.StartsWith("Turntimber"));
    }

    // Batch 1035: Search cast Summoner's Pact with one land, couldn't pay {2}{G}{G} at its next upkeep, and lost at 17 life.
    [Theory]
    [InlineData(1, true)]
    [InlineData(4, false)]
    public void Bot_doesnt_cast_a_pact_it_cant_pay_for(int forests, bool unpayable)
    {
        var game = Start();
        for (var n = 0; n < forests; n++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var pact = Put(game, Cards.Named("Summoner's Pact"), P0, Zone.Hand);
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Library);
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == pact);

        Assert.Equal(unpayable, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, cast));
    }

    // Batch 1035: at 5 life against 9 power Search tapped out for a creature with Cryptic Command ("tap all creatures your
    // opponents control") in hand, and died to the attack.
    [Theory]
    [InlineData(4, true)]
    [InlineData(8, false)]
    public void Bot_keeps_cryptic_command_up_against_a_lethal_attack(int islands, bool held)
    {
        var game = Start();
        for (var n = 0; n < islands; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var wurm = Put(game, Cards.Named("Wind Drake"), P0, Zone.Hand);
        Put(game, Cards.Named("Cryptic Command"), P0, Zone.Hand);
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        game.Emit(new LifeChanged(P0, -15, "test"));
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wurm);

        Assert.Equal(held, MTGEngine.Agents.Heuristics.Restraint.SpendsLifeSaver(game.State, P0, cast));
    }
}
