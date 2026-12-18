using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventy (a checkpoint), from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSeventyTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void The_bots_dont_exile_a_spirit_guide_for_mana_with_nothing_to_spend_it_on(bool bolt, bool restrained)
    {
        // Search exiled Simian Spirit Guide for {R} and the mana emptied unspent.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var guide = Put(game, Cards.Named("Simian Spirit Guide"), P0, Zone.Hand);
        if (bolt)
            Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        var exile = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == guide);
        Assert.Equal(restrained, Restraint.RitualForNothing(game.State, P0, exile));
    }

    [Fact]
    public void A_tokens_quoted_dies_trigger_read_as_a_spell_effect_is_the_tokens_own()
    {
        // Hunt for Specimens' Pest died blocking and its controller gained no life.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Swamp"), P0);
        var hunt = Put(game, Cards.Named("Hunt for Specimens"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == hunt), P0);
        game.ResolveStack();
        var pest = game.State.Battlefield.Single(x => x.IsToken).Id;
        var life = game.State.Player(P0).Life;
        game.Destroy(pest);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(life + 1, game.State.Player(P0).Life);
    }

    sealed class TargetsOnly(PlayerId who) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Any(x => x.Player == who) => DecisionResponse.Of(targets.Candidates.Where(x => x.Player == who)),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    [Fact]
    public void Any_number_of_target_players_is_only_the_players_targeted()
    {
        // Tinybones Joins Up aimed at the opponent alone: its controller discarded too.
        var P1 = new PlayerId(1);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new TargetsOnly(P1), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Hand);
        var mine = game.State.Player(P0).Hand.Count;
        var theirs = game.State.Player(P1).Hand.Count;
        Put(game, Cards.Named("Tinybones Joins Up"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(mine, game.State.Player(P0).Hand.Count);
        Assert.Equal(theirs - 1, game.State.Player(P1).Hand.Count);
    }
}
