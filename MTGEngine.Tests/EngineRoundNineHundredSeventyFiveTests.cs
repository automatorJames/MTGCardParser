namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventy-five, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSeventyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    [Theory]
    [InlineData("Aether Vial")]
    [InlineData("Savannah Lions")]
    public void A_land_that_costs_life_pays_last(string spell)
    {
        // Horizon Canopy was tapped, for 1 life, beside an untapped Plains for one-mana spells.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var canopy = Put(game, Cards.Named("Horizon Canopy"), P0);
        var plains = Put(game, Cards.Basic("Plains"), P0);
        var card = Put(game, Cards.Named(spell), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Assert.True(game.State.Object(plains).Tapped);
        Assert.False(game.State.Object(canopy).Tapped);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_bots_pay_for_an_untapped_shock_land_only_to_use_it(bool spell)
    {
        // Search paid 2 life at 6 for Stomping Ground to enter untapped and cast nothing.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library, P0);
        Put(game, Cards.Basic("Plains"), P0);
        if (spell)
            Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        Assert.Equal(spell, MTGEngine.Agents.Heuristics.Restraint.UntappedLandHelps(game.State, P0));
    }

    [Fact]
    public void A_tokens_keyword_and_quoted_ability_are_its_own()
    {
        // Stinging Hivemaster's Mite, "with toxic 1 and 'this token can't block'", blocked Mayhem Devil.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var hivemaster = Put(game, Cards.Named("Stinging Hivemaster"), P0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0);
        game.Destroy(hivemaster);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var mite = Characteristics.Of(game.State, Assert.Single(game.State.Battlefield, x => x.IsToken));
        Assert.True(mite.HasKeyword("Toxic"));
        Assert.True(mite.Cant("Block"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(bears)).Cant("Block"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ashiok_stops_each_player_searching_by_an_opponents_effect(bool ashiok)
    {
        // Search's Field of Ruin still fetched a Swamp beside the opponent's Ashiok, Dream Render.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Picker(), new Picker(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Swamp"), P0);
        var field = Put(game, Cards.Named("Field of Ruin"), P0);
        Put(game, Cards.Named("Field of Ruin"), P1);
        if (ashiok)
            Put(game, Cards.Named("Ashiok, Dream Render"), P1);
        var library = game.State.Player(P0).Library.Count;
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == field && x.Text.Contains("Destroy", StringComparison.OrdinalIgnoreCase));
        game.Take(activate, P0);
        game.ResolveStack();
        Assert.Equal(ashiok ? library : library - 1, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void Only_what_follows_then_is_asked()
    {
        // Uro's land: "You may: Whenever uro enters or attacks, you gain 3 life and draw a card, then you may put …".
        Assert.Equal("You may put a land card from your hand onto the battlefield?",
            Interpreter.MayPrompt(Interpreter.MaySentence(
                "whenever {this} enters or attacks, you gain 3 life and draw a card, then you may put a land card from your hand onto the battlefield.")));
    }

    sealed class Picker : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }
}
