namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twelve, from harness playtests: a phased-out permanent is treated as though it doesn't
/// exist (702.26b), so Phyrexian Dreadnought phased out in answer to its own trigger isn't sacrificed; a card exiled face
/// down (Scroll Rack) and put back on the library stays known only to those who knew it; Reflecting Pool adds a mana a
/// land you control could produce.
/// </summary>
public sealed class EngineRoundNineHundredTwelveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            YesNo => new DecisionResponse(Yes: yes),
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
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker me = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), me ?? new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void A_phased_out_dreadnought_isnt_sacrificed_by_its_own_trigger()
    {
        var game = Started(new Agent(yes: false));
        var dreadnought = Put(game, Cards.Named("Phyrexian Dreadnought"), P0);
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        game.Emit(new PhaseChanged(dreadnought, true));
        game.ResolveStack();
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Battlefield, game.State.Object(dreadnought).Zone);
    }

    [Fact]
    public void A_dreadnought_left_in_is_sacrificed()
    {
        var game = Started(new Agent(yes: false));
        var dreadnought = Put(game, Cards.Named("Phyrexian Dreadnought"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(dreadnought).Zone);
    }

    [Fact]
    public void A_phased_out_permanent_isnt_moved_by_an_effect()
    {
        var game = Started();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        game.Emit(new PhaseChanged(bear, true));
        game.MoveToZone(bear, Zone.Graveyard);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        game.Emit(new PhaseChanged(bear, false));
        game.MoveToZone(bear, Zone.Graveyard);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void A_card_exiled_face_down_and_put_on_the_library_stays_hidden_from_the_opponent()
    {
        var game = Started();
        var card = Put(game, Cards.Vanilla("Secret", "{1}", 1, 1), P0, Zone.Hand);
        game.MoveToZone(card, Zone.Exile);
        game.Emit(new TurnedFace(card, true, P0));
        game.MoveToZone(card, Zone.Library, position: 0);
        Assert.False(game.State.Object(card).IsKnownTo(P1));
        Assert.True(game.State.Object(card).IsKnownTo(P0));
    }

    [Fact]
    public void A_card_exiled_face_up_and_put_on_the_library_is_known_to_everyone()
    {
        var game = Started();
        var card = Put(game, Cards.Vanilla("Open", "{1}", 1, 1), P0, Zone.Hand);
        game.MoveToZone(card, Zone.Exile);
        game.MoveToZone(card, Zone.Library, position: 0);
        Assert.True(game.State.Object(card).IsKnownTo(P1));
    }

    [Fact]
    public void Reflecting_pool_adds_what_a_plains_could()
    {
        var game = Started();
        Put(game, Cards.Basic("Plains"), P0);
        var pool = Put(game, Cards.Named("Reflecting Pool"), P0);
        // Payment taps it for a spell; by hand, it's offered for white, as the Plains makes.
        game.TapsForManaByHand = [P0];
        var tap = Assert.Single(game.LegalActions(P0).OfType<TapForMana>(), x => x.Source == pool);
        Assert.Equal(Color.White, tap.Color);
        game.Take(tap, P0);
        Assert.Equal(1, game.State.Player(P0).Pool.Total);
        Assert.Equal(1, game.State.Player(P0).Pool.Colored[Color.White]);
    }

    [Fact]
    public void Reflecting_pool_pays_for_a_white_spell()
    {
        var game = Started();
        Put(game, Cards.Basic("Plains"), P0);
        Put(game, Cards.Named("Reflecting Pool"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", "{W}{W}", 2, 2), P0, Zone.Hand);
        Assert.Contains(game.LegalActions(P0), x => x is CastSpell c && c.Card == spell);
    }
}
