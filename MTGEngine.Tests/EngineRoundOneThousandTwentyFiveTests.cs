using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyFiveTests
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

    // Batch 1025: Search played Boros Garrison as its only land on turn 1; it returned itself, and the land drop was lost.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bots_play_no_bounce_land_with_nothing_else_to_return(bool search)
    {
        var game = Start();
        var garrison = Put(game, Cards.Named("Boros Garrison"), P0, Zone.Hand);
        var furnace = Put(game, Cards.Named("Great Furnace"), P0, Zone.Hand);
        Put(game, Cards.Named("Serra Angel"), P0, Zone.Hand);
        var options = game.LegalActions(P0);
        var prompt = new ChooseAction(P0, options);
        var chosen = search
            ? options[new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 4, Seed: 1, Parallelism: 1)).Decide(game, prompt).Index]
            : options[new MTGEngine.Agents.Heuristics.HeuristicAgent(0).Decide(game.State, prompt).Index];

        Assert.Equal(new PlayLand(furnace), chosen);
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.ReturnsOnlyItself(game.State, P0, new PlayLand(garrison)));
        // Negative case: with a land out, the Garrison has one to return.
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.ReturnsOnlyItself(game.State, P0, new PlayLand(garrison)));
    }

    // Batch 1025: Search sacrificed Alchemist's Vial on its own turn at a tapped Griselbrand, with no creature able to attack.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Bot_saves_its_vial_when_no_combat_can_change(bool attackerReady, bool pointless)
    {
        var game = Start();
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var vial = Put(game, Cards.Named("Alchemist's Vial"), P0, Zone.Battlefield);
        if (attackerReady)
            game.Emit(new SummoningSicknessCleared(P0));
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        if (attackerReady)
            game.Emit(new SummoningSicknessCleared(P0));
        var griselbrand = Put(game, Cards.Named("Griselbrand"), P1, Zone.Battlefield);
        game.Tap(griselbrand, P1);
        var sacrifice = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vial);

        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, sacrifice));
    }

    // Batch 1025: Paradoxical Outcome returned only Manifold Key of Search's Mox Opal, Manifold Key and others, drawing one card.
    [Fact]
    public void Bot_paradoxical_outcome_returns_its_cheap_permanents()
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Named("Volcanic Island"), P0, Zone.Battlefield);
        var key = Put(game, Cards.Named("Manifold Key"), P0, Zone.Battlefield);
        var opal = Put(game, Cards.Named("Mox Opal"), P0, Zone.Battlefield);
        var angel = Put(game, Cards.Named("Serra Angel"), P0, Zone.Battlefield);
        foreach (var _ in Enumerable.Range(0, 5)) Put(game, Cards.Basic("Island"), P0, Zone.Library);
        var outcome = Put(game, Cards.Named("Paradoxical Outcome"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == outcome), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(key).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(opal).Zone);
        // Negative case: a costly creature stays.
        Assert.Equal(Zone.Battlefield, game.State.Object(angel).Zone);
    }

    sealed class NamesHumans : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseOne one when one.Options.Contains("Human") => new DecisionResponse(one.Options.IndexOf("Human")),
            ChooseOne => new DecisionResponse(0),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            _ => DecisionResponse.Pass,
        };
    }

    // Wave-4 note: Cavern of Souls made every creature spell of the chosen type uncounterable while it was out, whatever mana
    // paid for it; only one its colored mana paid for is.
    [Theory]
    [InlineData(true, Zone.Stack)]
    [InlineData(false, Zone.Graveyard)]
    public void Cavern_of_souls_makes_only_the_spell_its_mana_paid_for_uncounterable(bool cavernMana, Zone ends)
    {
        var game = Start(new NamesHumans());
        Put(game, Cards.Named("Cavern of Souls"), P0, Zone.Battlefield);
        if (!cavernMana)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var bear = Put(game, Cards.Vanilla("Test Soldier", "{G}", 2, 2, "Human"), P0, Zone.Hand);
        if (!cavernMana)
        {
            // (The Cavern tapped for nothing first, so the Forest pays.)
            var cavern = game.State.Battlefield.First(x => x.Card.Name == "Cavern of Souls").Id;
            game.Tap(cavern, P0);
        }

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        game.CounterSpell(bear);

        Assert.Equal(ends, game.State.Object(bear).Zone);
    }
}
