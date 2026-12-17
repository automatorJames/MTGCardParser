namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and three, from harness playtests: mana abilities that cost more than a tap of a kind payment
/// may spend ("{t}, sacrifice this artifact", Lotus Petal; "{t}, remove a mining counter", Gemstone Mine) count for what
/// can be cast, and payment spends them only after everything else. A cost that takes other cards (Lion's Eye Diamond's
/// "discard your hand") stays the player's to pay by hand.
/// </summary>
public sealed class EngineRoundNineHundredThreeTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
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
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static Game EmptyHanded()
    {
        var game = Started();
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);

        return game;
    }

    static bool Castable(Game game, ObjectId spell) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell);

    [Fact]
    public void Lotus_petal_counts_toward_a_spell_and_is_sacrificed_to_pay_for_it()
    {
        var game = EmptyHanded();
        var swamp = Put(game, Cards.Basic("Swamp"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", "{1}{B}", 2, 2), P0, Zone.Hand);
        Assert.False(Castable(game, spell));
        var petal = Put(game, Cards.Named("Lotus Petal"), P0);
        Assert.True(Castable(game, spell));
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(petal).Zone);
        Assert.True(game.State.Object(swamp).Tapped);
    }

    [Fact]
    public void Lotus_petal_is_kept_when_lands_pay()
    {
        var game = EmptyHanded();
        Put(game, Cards.Basic("Swamp"), P0);
        Put(game, Cards.Basic("Swamp"), P0);
        var petal = Put(game, Cards.Named("Lotus Petal"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", "{1}{B}", 2, 2), P0, Zone.Hand);
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(petal).Zone);
        Assert.False(game.State.Object(petal).Tapped);
    }

    [Theory]
    [InlineData(3, 2, Zone.Battlefield)]
    [InlineData(1, 0, Zone.Graveyard)]
    public void Gemstone_mine_pays_with_a_counter_and_goes_with_its_last(int counters, int left, Zone ends)
    {
        var game = EmptyHanded();
        var mine = Put(game, Cards.Named("Gemstone Mine"), P0);
        var have = game.State.Object(mine).Counters?.GetValueOrDefault("mining") ?? 0;
        if (have != counters)
            game.Emit(new CountersChanged(mine, "mining", counters - have));
        var spell = Put(game, Cards.Vanilla("Spell", "{G}", 1, 1), P0, Zone.Hand);
        Assert.True(Castable(game, spell));
        game.Take(new CastSpell(spell), P0);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Assert.Equal(ends, game.State.Object(mine).Zone);
        if (ends == Zone.Battlefield)
            Assert.Equal(left, game.State.Object(mine).Counters.GetValueOrDefault("mining"));
    }

    [Fact]
    public void Gemstone_mine_with_no_counters_pays_nothing()
    {
        var game = EmptyHanded();
        var mine = Put(game, Cards.Named("Gemstone Mine"), P0);
        var have = game.State.Object(mine).Counters?.GetValueOrDefault("mining") ?? 0;
        if (have > 0)
            game.Emit(new CountersChanged(mine, "mining", -have));
        var spell = Put(game, Cards.Vanilla("Spell", "{G}", 1, 1), P0, Zone.Hand);
        Assert.False(Castable(game, spell));
    }

    [Fact]
    public void Lions_eye_diamond_is_spent_when_nothing_else_pays()
    {
        // "Discard your hand, sacrifice": activated by hand it would discard the spell too, so payment spends it, while
        // casting, with the spell on the stack (engine round 922).
        var game = EmptyHanded();
        Put(game, Cards.Named("Lion's Eye Diamond"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", "{B}", 1, 1), P0, Zone.Hand);
        Assert.True(Castable(game, spell));
    }
}
