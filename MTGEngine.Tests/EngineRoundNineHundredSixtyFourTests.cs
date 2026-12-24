namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty-four, from the per-card sweep (ConsoleUtility sweep) and Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSixtyFourTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Watcher : IDecisionMaker
    {
        public List<Decision> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1)).Take(targets.Max)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Fact]
    public void A_modes_text_names_the_card_not_the_placeholder()
    {
        // "Choose a mode" offered "{this} deals 3 damage to target creature." (Abrade and 160 more).
        var me = new Watcher();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new Watcher(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Mountain"), P0);
        Put(game, Cards.Named("Grizzly Bears"), new PlayerId(1));
        // (An artifact too, so there is a mode to choose: a lone possible one isn't asked about.)
        Put(game, Cards.Named("Ornithopter"), new PlayerId(1));
        var abrade = Put(game, Cards.Named("Abrade"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == abrade), P0);
        var modes = me.Seen.OfType<ChooseOne>().First(x => x.Prompt.StartsWith("Choose a mode", StringComparison.Ordinal));
        Assert.Contains(modes.Options, x => x.StartsWith("Abrade deals 3 damage", StringComparison.Ordinal));
        Assert.DoesNotContain(modes.Options, x => x.Contains("{this}"));
    }

    sealed class Yes : IDecisionMaker
    {
        public List<Decision> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1)).Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Blight_herder_asks_only_with_exiled_cards_to_put(int exiled)
    {
        var me = new Yes();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new Yes(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Forest"), P0);
        for (var i = 0; i < exiled; i++)
            Put(game, Cards.Named("Grizzly Bears"), new PlayerId(1), Zone.Exile);
        var herder = Put(game, Cards.Named("Blight Herder"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == herder), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(exiled > 0, me.Seen.OfType<YesNo>().Any());
        Assert.Equal(exiled > 0 ? 3 : 0, game.State.Battlefield.Count(x => x.IsToken));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_replacement_applies_to_creatures_dying_with_its_source(bool etchingDies)
    {
        // Etching of Kumano traded with an Old-Growth Troll in combat; the Troll died (and came back) instead of being exiled.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 30)), new Watcher(), new Watcher(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var etching = Put(game, Cards.Named("Kumano's Pupils"), new PlayerId(1));
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        game.DealDamageAtOnce([(etching, TargetRef.Of(bear), 2), (bear, TargetRef.Of(etching), etchingDies ? 9 : 1)], combat: true);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(etchingDies ? Zone.Graveyard : Zone.Battlefield, game.State.Object(etching).Zone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stubborn_denial_counters_outright_with_ferocious_else_unless_paid(bool ferocious)
    {
        // It resolved and did nothing: no counter, no {1} asked.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 30)), new Yes(), new Yes(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var P1 = new PlayerId(1);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Mountain"), P1);
        Put(game, Cards.Basic("Island"), P0);
        if (ferocious)
            Put(game, Cards.Named("Craw Wurm"), P0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Hand);
        var denial = Put(game, Cards.Named("Stubborn Denial"), P0, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == denial), P0);
        game.ResolveStack();
        // Without ferocious, the Bolt's controller has a Mountain left and pays.
        Assert.Equal(ferocious ? 20 : 17, game.State.Player(P0).Life);
    }
}
