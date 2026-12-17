using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and two, from harness playtests. Madness asked to cast the discarded card in the middle of
/// what discarded it (Frantic Search's lands weren't untapped yet to pay for it): the choice now waits for the next time
/// a player would receive priority (702.35a). And the Search bot no longer taps a pain land for its colored mana on its
/// own (Yavimaya Coast at the beginning of combat with nothing to cast).
/// </summary>
public sealed class EngineRoundNineHundredTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(Func<GameState, ChooseTargets, IEnumerable<TargetRef>> pick = null) : IDecisionMaker
    {
        public List<(Decision Decision, int UntappedLands)> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add((decision, state.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand && !x.Tapped)));
            return decision switch
            {
                ChooseTargets targets when pick?.Invoke(state, targets) is { } picked => DecisionResponse.Of(picked),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), new Agent(), 0);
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

    // 1. Madness waits for what discarded the card.

    [Fact]
    public void Madness_is_offered_after_frantic_search_untaps_its_lands()
    {
        ObjectId rootwalla = default;
        var agent = new Agent((state, targets) =>
            targets.Prompt.Contains("discard", StringComparison.OrdinalIgnoreCase)
                ? targets.Candidates.Where(x => x.Object == rootwalla).Concat(targets.Candidates.Where(x => x.Object != rootwalla)).Take(targets.Min)
                : targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value) is { Tapped: true }).Take(targets.Max));
        var game = Started(agent);
        var lands = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Island"), P0)).ToList();
        rootwalla = Put(game, Cards.Named("Basking Rootwalla"), P0, Zone.Hand);
        var search = Put(game, Cards.Named("Frantic Search"), P0, Zone.Hand);
        game.Take(new CastSpell(search), P0);
        Assert.All(lands, id => Assert.True(game.State.Object(id).Tapped));
        Settle(game);

        var madness = agent.Asked.Single(x => x.Decision is YesNo yes && yes.Prompt.Contains("madness"));
        Assert.Equal(3, madness.UntappedLands);
        Assert.Equal(Zone.Battlefield, game.State.Object(rootwalla).Zone);
    }

    [Fact]
    public void A_madness_card_not_cast_goes_to_the_graveyard()
    {
        var no = new NoMadness();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), no, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var rootwalla = Put(game, Cards.Named("Basking Rootwalla"), P0, Zone.Hand);
        game.Discard(P0, rootwalla);
        Assert.Equal(Zone.Exile, game.State.Object(rootwalla).Zone);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(rootwalla).Zone);
        Assert.Equal(1, no.Asked);
    }

    sealed class NoMadness : IDecisionMaker
    {
        public int Asked { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo { Prompt: var prompt } && prompt.Contains("madness"))
                Asked++;
            return decision switch
            {
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                _ => new DecisionResponse(),
            };
        }
    }

    // 2. A pain land isn't tapped for nothing.

    [Fact]
    public void A_pain_lands_colored_mana_alone_is_pointless_but_payment_still_uses_it()
    {
        var game = Started();
        var coast = Put(game, Cards.Named("Yavimaya Coast"), P0);
        var abilities = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == coast).ToList();
        Assert.Single(abilities);
        Assert.True(Restraint.Pointless(game.State, P0, abilities[0]));
        // Payment still taps the land for {g} or {u} when a spell needs it.
        var spell = Put(game, Cards.Vanilla("Spell", "{G}", 1, 1), P0, Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.Equal(19, game.State.Player(P0).Life);
    }

    [Fact]
    public void A_plain_land_is_not_held_back_by_the_pain_rule()
    {
        var game = Started();
        var island = Put(game, Cards.Basic("Island"), P0);
        Assert.All(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == island), x => Assert.False(Restraint.Pointless(game.State, P0, x)));
    }
}
