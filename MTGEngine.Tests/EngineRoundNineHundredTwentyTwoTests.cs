namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty-two, payment from harness playtests: Undiscovered Paradise's and Lion's Eye
/// Diamond's mana count for what's castable and pay; City of Brass isn't tapped at 1 life (its damage is a trigger); an
/// animated Faerie Conclave is the last source a payment taps.
/// </summary>
public sealed class EngineRoundNineHundredTwentyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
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
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static bool Castable(Game game, ObjectId spell) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell && x.Alternative < 0);

    [Fact]
    public void Undiscovered_paradise_pays_and_goes_back_to_hand_next_untap()
    {
        var game = Started();
        Put(game, Cards.Basic("Island"), P0);
        var paradise = Put(game, Cards.Named("Undiscovered Paradise"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", "{W}{U}", 2, 2), P0, Zone.Hand);
        Assert.True(Castable(game, spell));
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(paradise).Tapped);
        Assert.Single(game.State.DelayedTriggers);
    }

    [Fact]
    public void Lions_eye_diamond_pays_last_discarding_the_rest_of_the_hand()
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"), P0);
        var diamond = Put(game, Cards.Named("Lion's Eye Diamond"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", "{3}{B}", 4, 4), P0, Zone.Hand);
        var other = Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        Assert.True(Castable(game, spell));
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(diamond).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(other).Zone);
    }

    [Fact]
    public void Lions_eye_diamond_isnt_spent_when_lands_pay()
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"), P0);
        var diamond = Put(game, Cards.Named("Lion's Eye Diamond"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", "{B}", 1, 1), P0, Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Battlefield, game.State.Object(diamond).Zone);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void City_of_brass_isnt_tapped_when_its_damage_would_kill(int life, bool castable)
    {
        var game = Started();
        Put(game, Cards.Named("City of Brass"), P0);
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test"));
        var spell = Put(game, Cards.Vanilla("Spell", "{G}", 1, 1), P0, Zone.Hand);
        Assert.Equal(castable, Castable(game, spell));
    }

    [Fact]
    public void An_animated_creature_land_is_tapped_last()
    {
        var game = Started();
        var conclave = Put(game, Cards.Named("Faerie Conclave"), P0);
        game.Emit(new Untapped(conclave));
        var wastes = Put(game, Cards.Named("Adarkar Wastes"), P0);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == conclave && !x.Text.StartsWith("{T}", StringComparison.OrdinalIgnoreCase)), P0);
        game.ResolveStack();
        Assert.True(Characteristics.Of(game.State, game.State.Object(conclave)).IsCreature);
        var spell = Put(game, Cards.Vanilla("Spell", "{1}", 1, 1), P0, Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.True(game.State.Object(wastes).Tapped);
        Assert.False(game.State.Object(conclave).Tapped);
    }
}
