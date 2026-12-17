namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and forty-six, from a Sonnet subagent playtest: Chain Lightning's "that player … may pay
/// {r}{r}" asked a player with every land tapped, who couldn't make {r}{r}; and Gilded Goose's "{t}, sacrifice a food: add one
/// mana of any color" wasn't counted toward what could be cast (a cost sacrificing another permanent wasn't one payment spent).
/// </summary>
public sealed class EngineRoundNineHundredFortySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public List<string> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo yesNo)
            {
                Asked.Add(yesNo.Prompt);
                return new DecisionResponse(Yes: false);
            }
            return decision switch
            {
                ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(P1)) => DecisionResponse.Of([TargetRef.Of(P1)]),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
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
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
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

    [Theory]
    // Two untapped Mountains: asked whether to pay {r}{r}.
    [InlineData(false, true)]
    // Both tapped: no {r}{r} to pay, nothing to ask.
    [InlineData(true, false)]
    public void Chain_lightnings_copy_offer_goes_only_to_a_player_who_can_pay_rr(bool tapped, bool asked)
    {
        var me = new Agent();
        var them = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), me, them, 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Mountain"), P0);
        for (var i = 0; i < 2; i++)
        {
            var mountain = Put(game, Cards.Basic("Mountain"), P1);
            if (tapped)
                game.Emit(new Tapped(mountain));
        }
        var bolt = Put(game, Cards.Named("Chain Lightning"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(asked, them.Asked.Count > 0);
    }

    [Theory]
    // {G}{G} floating, Tangled Florahedron and Gilded Goose with a Food: four mana for Wicked Wolf's {2}{G}{G}.
    [InlineData(true, true)]
    // Without the Food the Goose makes nothing: three.
    [InlineData(false, false)]
    public void Floating_mana_a_mana_creature_and_gilded_goose_pay_together(bool food, bool castable)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Tangled Florahedron // Tangled Vale"), P0);
        var goose = Put(game, Cards.Named("Gilded Goose"), P0);
        // (Its own Food, from entering, made now and cleared with any others.)
        Settle(game);
        foreach (var token in game.State.Battlefield.Where(x => x.Card.Name == "Food").Select(x => x.Id).ToList())
            game.MoveToZone(token, Zone.Graveyard);
        if (food)
            game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        var wolf = Put(game, Cards.Named("Wicked Wolf"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == wolf);
        Assert.Equal(castable, cast is not null);
        if (cast is null)
            return;
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(wolf).Zone);
        // The Goose tapped and its Food sacrificed for the fourth mana.
        Assert.True(game.State.Object(goose).Tapped);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Food");
    }

    [Fact]
    public void A_food_tokens_ability_is_offered_by_its_text()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), P0);
        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        var food = game.State.Battlefield.Single(x => x.Card.Name == "Food").Id;
        var option = Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == food);
        Assert.Equal("{2}, {T}, Sacrifice this token: You gain 3 life", option.Text);
    }
}
