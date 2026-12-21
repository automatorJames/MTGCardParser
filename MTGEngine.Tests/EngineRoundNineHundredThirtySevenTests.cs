using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty-seven, from harness playtests: payment tapped a Plains more than Replenish needed
/// (Ancient Tomb's second {C} left over); Forbid's "buyback—discard two cards" was never offered; and a bot misplay:
/// Wooded Foothills cracked at 4 life with lands enough.
/// </summary>
public sealed class EngineRoundNineHundredThirtySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public Func<TargetRef, bool> Aim = _ => true;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Where(Aim).ToList() is { Count: > 0 } aimed => DecisionResponse.Of(aimed.Take(Math.Max(1, targets.Min))),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), second ?? new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Payment_leaves_untapped_a_land_whose_mana_the_tombs_spare_covers()
    {
        var game = Started();
        Put(game, Cards.Basic("Plains"), P0);
        Put(game, Cards.Basic("Plains"), P0);
        Put(game, Cards.Named("Adarkar Wastes"), P0);
        Put(game, Cards.Named("Ancient Tomb"), P0);
        Put(game, Cards.Named("Skycloud Expanse"), P0);
        var spell = Put(game, Cards.Vanilla("Replenisher", "{3}{W}", 1, 1), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Controller == P0 && x.Tapped));
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void Payment_with_no_spare_mana_taps_one_land_a_mana()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Plains"), P0);
        var spell = Put(game, Cards.Vanilla("Bear", "{1}{W}", 2, 2), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0 && x.Tapped));
    }

    [Fact]
    public void Forbids_buyback_of_two_discarded_cards_returns_it_to_hand()
    {
        var you = new Agent();
        var game = Started(you);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Basic("Mountain"), P1);
        var bears = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bears), P1);
        you.Aim = x => x.Object == bears;
        var thrown = new[] { Put(game, Cards.Basic("Swamp"), P0, Zone.Hand), Put(game, Cards.Basic("Swamp"), P0, Zone.Hand) };
        var forbid = Put(game, Cards.Named("Forbid"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == forbid), P0);
        Assert.All(thrown, x => Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone));
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(forbid).Zone);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(20, false)]
    public void Wooded_foothills_isnt_cracked_at_low_life_with_lands_enough(int life, bool pointless)
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 6))
            Put(game, Cards.Basic("Mountain"), P0);
        var fetch = Put(game, Cards.Named("Wooded Foothills"), P0);
        // (A Mountain left to find: with none, the fetch is pointless at any life.)
        Put(game, Cards.Basic("Mountain"), P0, Zone.Library);
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test"));
        var crack = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == fetch);
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, crack));
    }
}
