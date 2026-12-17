namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty-three, from Sonnet subagent playtests: two creatures returned from the graveyard
/// gave Prized Amalgam two delayed returns; the first brought it back, the second moved it from the battlefield to the
/// battlefield, a new object.
/// </summary>
public sealed class EngineRoundNineHundredFiftyThreeTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Prized_amalgam_returns_once_however_many_creatures_came_back(int creatures)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var amalgam = Put(game, Cards.Named("Prized Amalgam"), Zone.Graveyard);
        for (var i = 0; i < creatures; i++)
        {
            var buried = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), Zone.Graveyard);
            game.MoveToZone(buried, Zone.Battlefield, P0);
            Settle(game);
        }
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(amalgam).Zone);
        Assert.Single(game.Log.OfType<ZoneMoved>(), x => x.Object == amalgam && x.To == Zone.Battlefield);
    }
    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Urzas_tower_without_the_others_is_still_a_mana_source(bool powerPlant, bool castable)
    {
        // "{t}: add {c}. if you control an urza's mine and an urza's power-plant, add {c}{c}{c} instead": {c} without them.
        var game = Started();
        Put(game, Cards.Named("Urza's Tower"));
        if (powerPlant)
            Put(game, Cards.Named("Urza's Power Plant"));
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var karn = Put(game, Cards.Named("Karn, the Great Creator"), Zone.Hand);
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == karn));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chromatic_sphere_can_be_paid_for_by_urzas_tower(bool tower)
    {
        // "{1}, {t}, sacrifice this artifact: add one mana of any color. draw a card": activated by hand, its {1} from the Tower.
        var game = Started();
        if (tower)
            Put(game, Cards.Named("Urza's Tower"));
        var sphere = Put(game, Cards.Named("Chromatic Sphere"));
        Assert.Equal(tower, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == sphere));
    }

    [Theory]
    [InlineData("Bear", Zone.Hand)]
    [InlineData("Ogre", Zone.Graveyard)]
    public void Kellan_puts_the_revealed_card_away_not_himself(string top, Zone to)
    {
        // "Whenever Kellan attacks, reveal the top card of your library. If it's a creature card with mana value 3 or less,
        // put it into your hand. Otherwise, you may put it into your graveyard."
        var game = Started();
        var kellan = Put(game, Cards.Named("Kellan, Daring Traveler // Journey On"));
        var card = Put(game, top == "Bear" ? Cards.Vanilla("Bear", "{1}{G}", 2, 2) : Cards.Vanilla("Ogre", "{4}{R}", 4, 4), Zone.Library);
        game.MoveToZone(card, Zone.Library, P0, position: 0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [kellan]));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(kellan).Zone);
        Assert.Equal(to, game.State.Object(card).Zone);
    }

    [Theory]
    [InlineData(false, 4, 1)]
    [InlineData(true, 3, 2)]
    public void Delve_exiles_the_graveyard_before_tapping_lands(bool flashback, int exiled, int tapped)
    {
        // Murderous Cut {4}{b} with four cards in the graveyard: all four exiled, a Swamp tapped; with one of them a flashback
        // card it's kept, and a second land tapped.
        var game = Started();
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Swamp"));
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), Zone.Graveyard);
        var kept = Put(game, flashback ? Cards.Named("Deep Analysis") : Cards.Basic("Forest"), Zone.Graveyard);
        var cut = Put(game, Cards.Named("Murderous Cut"), Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cut), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(exiled, game.State.InZone(Zone.Exile, P0).Count());
        Assert.Equal(tapped, game.State.Battlefield.Count(x => x.Tapped));
        Assert.Equal(flashback ? Zone.Graveyard : Zone.Exile, game.State.Object(kept).Zone);
    }
}
