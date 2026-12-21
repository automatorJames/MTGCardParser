using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyOneTests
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

    // Checkpoint r1030 (simulate): Illusionary Mask's ability resolved 82 times with no creature card in hand to cast, and
    // Muse Vessel's "choose a card exiled with this artifact" 38 times with none exiled with it.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Illusionary_mask_with_no_creature_in_hand_is_pointless(bool creatureInHand, bool pointless)
    {
        var game = Start();
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var mask = Put(game, Cards.Named("Illusionary Mask"), P0, Zone.Battlefield);
        if (creatureInHand)
            Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mask);

        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, activate));
    }

    [Fact]
    public void Muse_vessel_with_nothing_exiled_doesnt_choose_among_nothing()
    {
        var game = Start();
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var vessel = Put(game, Cards.Named("Muse Vessel"), P0, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));
        var second = game.State.Object(vessel).Card.Abilities.Select((a, i) => (a, i)).Where(x => x.a is ActivatedAbility).Last().i;
        var choose = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vessel && x.Index == second);

        Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, choose));
    }

    sealed class TakesAll : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            _ => new DecisionResponse(),
        };
    }

    // Sweep backlog row 4: Silver Surfer, Cosmic Voyager's "if a land enters this way, it enters tapped" was judged as the
    // trigger resolved, before anything returned, and skipped.
    [Fact]
    public void Silver_surfers_blinked_lands_return_tapped_at_the_end_step()
    {
        var game = Start(new TakesAll());
        var land = Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var surfer = Put(game, Cards.Named("Silver Surfer, Cosmic Voyager"), P0, Zone.Hand);
        var before = game.Log.Count;
        game.MoveToZone(surfer, Zone.Battlefield);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(land).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(bears).Zone);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(land).Zone);
        Assert.True(game.State.Object(land).Tapped);
        Assert.False(game.State.Object(bears).Tapped);
        Assert.DoesNotContain(game.Log.Skip(before), x => x is EffectSkipped);
    }

    // Open item: Dance of Many's "exile the token" and "when the token leaves the battlefield, sacrifice this enchantment"
    // named the token its enters trigger made, from abilities of their own, and found nothing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dance_of_many_and_its_token_leave_together(bool danceLeaves)
    {
        var game = Start(new TakesAll());
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var dance = Put(game, Cards.Named("Dance of Many"), P0, Zone.Hand);
        game.MoveToZone(dance, Zone.Battlefield);
        Settle(game);
        var token = game.State.Battlefield.Single(x => x.IsToken && x.Controller == P0).Id;

        game.MoveToZone(danceLeaves ? dance : token, Zone.Graveyard);
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == token);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(dance).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bears).Zone);
    }
}
