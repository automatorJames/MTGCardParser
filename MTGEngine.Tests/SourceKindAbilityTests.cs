namespace MTGEngine.Tests;

/// <summary>
/// Abilities by what their source isn't or is: "counter target activated or triggered ability from a noncreature source"
/// (Emerald Dragon's Dissonant Wave), "copy target activated or triggered ability you control from a colorless source"
/// (Abstruse Archaic); and Monster Manual's Zoological Study, "mill five cards, then return a creature card milled this way
/// to your hand".
/// </summary>
public sealed class SourceKindAbilityTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent : IDecisionMaker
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

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static Game Started(CardDefinition library)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (library, 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Begin(Game game, ObjectId source) =>
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);

    static bool CanCastAdventure(Game game, ObjectId card) =>
        game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == Game.BackFaceCast);

    [Fact]
    public void Dissonant_wave_counters_only_an_ability_from_a_noncreature_source()
    {
        var game = Started(Cards.Basic("Forest"));
        var splitter = Put(game, Cards.Named("Bonesplitter"));
        var whelp = Put(game, Cards.Named("Dragon Whelp"));
        Put(game, Cards.Basic("Mountain"));
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Forest"));
        var dragon = Put(game, Cards.Named("Emerald Dragon // Dissonant Wave"), Zone.Hand);

        Assert.False(CanCastAdventure(game, dragon));
        // The whelp's pump is a creature's ability.
        Begin(game, whelp);
        Assert.False(CanCastAdventure(game, dragon));
        Settle(game);
        // Bonesplitter's equip is an artifact's.
        Begin(game, splitter);
        Assert.True(CanCastAdventure(game, dragon));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == dragon && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        Assert.Null(game.State.Object(splitter).AttachedTo);
        Assert.Equal(Zone.Exile, game.State.Object(dragon).Zone);
    }

    [Fact]
    public void Abstruse_archaic_copies_only_an_ability_from_a_colorless_source()
    {
        var game = Started(Cards.Basic("Forest"));
        var archaic = Put(game, Cards.Named("Abstruse Archaic"));
        var splitter = Put(game, Cards.Named("Bonesplitter"));
        var whelp = Put(game, Cards.Named("Dragon Whelp"));
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Mountain"));
        Put(game, Cards.Basic("Forest"));
        bool Offered() => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == archaic);

        Begin(game, whelp);
        Assert.False(Offered());
        Settle(game);
        Begin(game, splitter);
        Assert.True(Offered());
    }

    [Fact]
    public void Zoological_study_mills_five_and_returns_a_creature_milled()
    {
        var game = Started(Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Forest"));
        var manual = Put(game, Cards.Named("Monster Manual // Zoological Study"), Zone.Hand);
        int InHand() => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);
        int InGraveyard() => game.State.Objects.Values.Count(x => x.Zone == Zone.Graveyard && x.Owner == P0);
        var (hand, graveyard) = (InHand(), InGraveyard());

        Assert.True(CanCastAdventure(game, manual));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == manual && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);

        // The adventure left the hand and a bear came back; four of the five milled stay.
        Assert.Equal(hand, InHand());
        Assert.Equal(graveyard + 4, InGraveyard());
        Assert.Equal(Zone.Exile, game.State.Object(manual).Zone);
    }
}
