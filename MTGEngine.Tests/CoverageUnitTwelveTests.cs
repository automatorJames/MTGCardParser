using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 12: additional beginning phases, "can't lose life", "damage doesn't cause you to lose life", "dealt damage to another creature", tokens that carry their own abilities, and other reworded lines.</summary>
public sealed class CoverageUnitTwelveTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Takes what's offered: yes, the most, the first; never blocks. The first <c>coin</c> decides nothing here (flips use the game's dice).</summary>
    sealed class Eager : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
            _ => _rest.Decide(state, decision),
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

    static readonly CardDefinition Bear = Cards.Vanilla("Test Bear", "{1}{G}", 2, 2, "Bear");

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(1, P0));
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

    static void Cast(Game game, string name, params (Color Color, int Count)[] mana)
    {
        var card = Put(game, Cards.Named(name), P0, Zone.Hand);
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P0, color, count));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
    }

    static int Begun(Game game, Step step) => game.StepsBegunThisTurn(step);

    [Fact]
    public void The_sphinx_adds_an_untap_upkeep_and_draw_step_once()
    {
        var game = Start();
        Put(game, Cards.Named("Sphinx of the Second Sun"), P0);
        var hand = game.P0().Hand.Count;

        game.PlayTurn(P0);

        Assert.Equal((2, 2, 2), (Begun(game, Step.Untap), Begun(game, Step.Upkeep), Begun(game, Step.Draw)));
        Assert.Equal(1, Begun(game, Step.Main2));
        Assert.Equal(hand + 2, game.P0().Hand.Count);
        // The attacker untapped in the second untap step.
        Assert.False(game.Find("Sphinx of the Second Sun").Tapped);
        Assert.Equal(14, game.P1().Life);
    }

    [Fact]
    public void The_sphinx_does_nothing_in_the_opponents_turn()
    {
        var game = Start();
        Put(game, Cards.Named("Sphinx of the Second Sun"), P0);

        game.PlayTurn(P1);

        Assert.Equal(1, Begun(game, Step.Untap));
    }

    [Theory]
    [InlineData("Karlach, Fury of Avernus")]
    [InlineData("Scourge of the Throne")]
    public void One_more_combat_follows_the_first_and_no_third(string name)
    {
        var game = Start();
        Put(game, Cards.Named(name), P0);

        game.PlayTurn(P0);

        Assert.Equal(2, Begun(game, Step.BeginCombat));
    }

    [Fact]
    public void The_scourge_needs_the_player_with_the_most_life()
    {
        var game = Start();
        Put(game, Cards.Named("Scourge of the Throne"), P0);
        game.Emit(new LifeChanged(P1, -5, "test"));

        game.PlayTurn(P0);

        Assert.Equal(1, Begun(game, Step.BeginCombat));
    }

    [Fact]
    public void Everybody_lives_through_damage_and_loss_but_can_gain_life()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Cast(game, "Everybody Lives!", (Color.White, 6));

        game.DealDamage(bear, TargetRef.Of(P1), 30, combat: false);
        game.ChangeLife(P1, -3, "test");
        Assert.Equal(20, game.P1().Life);
        Assert.Contains(game.State.ThisTurnEventList, x => x is DamageDealt { Amount: 30 });
        game.ChangeLife(P1, 2, "test");
        Assert.Equal(22, game.P1().Life);
        Assert.True(game.CantPayLife(P0));

        game.Emit(new StepBegan(Step.Cleanup, P0));
        game.Emit(new TemporaryEffectsExpired(1));
        game.Emit(new TurnBegan(2, P1));
        game.DealDamage(bear, TargetRef.Of(P1), 3, combat: false);
        Assert.Equal(19, game.P1().Life);
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 17)]
    public void The_archon_keeps_only_the_monarch_from_losing_life_to_damage(bool monarch, int life)
    {
        var game = Start();
        Put(game, Cards.Named("Archon of Coronation"), P0);
        Settle(game);
        if (!monarch)
            game.Emit(new BecameMonarch(P1));
        var theirs = Put(game, Bear, P1);

        game.DealDamage(theirs, TargetRef.Of(P0), 3, combat: false);

        Assert.Equal(life, game.P0().Life);
        // Only damage: an effect's loss still counts.
        game.ChangeLife(P0, -1, "test");
        Assert.Equal(life - 1, game.P0().Life);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Wolverine_grows_after_damaging_another_creature_even_one_that_died(bool creature, int counters)
    {
        var game = Start();
        var wolverine = Put(game, Cards.Named("Wolverine, Best There Is"), P0);
        var theirs = Put(game, Bear, P1);
        game.DealDamage(wolverine, creature ? TargetRef.Of(theirs) : TargetRef.Of(P1), 2, combat: false);
        Settle(game);
        Assert.Equal(!creature, game.State.Battlefield.Any(x => x.Id == theirs));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(counters, game.State.Object(wolverine).CountersOf("+1/+1"));
    }

    [Fact]
    public void Each_reef_worm_token_carries_the_next_ones_trigger()
    {
        var game = Start();
        var dying = Put(game, Cards.Named("Reef Worm"), P0);
        foreach (var (subtype, power) in new[] { ("Fish", 3), ("Whale", 6), ("Kraken", 9) })
        {
            game.MoveToZone(dying, Zone.Graveyard, P0);
            Settle(game);
            var token = Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains(subtype));
            Assert.Equal(power, Characteristics.Of(game.State, token).Power);
            dying = token.Id;
        }
        game.MoveToZone(dying, Zone.Graveyard, P0);
        Settle(game);
        Assert.Empty(game.BattlefieldOf(0));
    }

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(20, 1, 0)]
    public void Heaven_sent_draws_only_when_its_damage_took_the_last_life(int life, int exiled, int won)
    {
        var game = Start();
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        var saga = Put(game, Cards.Named("Heaven Sent"), P0);
        game.Emit(new CountersChanged(saga, "lore", 3 - game.State.Object(saga).CountersOf("lore")));
        Settle(game);

        Assert.Equal(won == 1, game.P1().Lost);
        Assert.Equal(exiled, game.State.Objects.Values.Count(x => x.Id == saga && x.Zone == Zone.Exile));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 0)]
    public void Geths_summons_needs_three_poison_counters(int poison, int theirs)
    {
        var game = Start();
        game.Emit(new PoisonChanged(P1, poison));
        Put(game, Bear, P1, Zone.Graveyard);
        Cast(game, "Geth's Summons", (Color.Black, 6));

        Assert.Equal(theirs, game.BattlefieldOf(0).Count(x => x.Owner == P1));
    }

    [Fact]
    public void Stoneforged_blade_is_an_equipment_that_equips_for_nothing()
    {
        var game = Start();
        Put(game, Bear, P0);
        var nahiri = Put(game, Cards.Named("Nahiri, the Lithomancer"), P0);
        game.Emit(new CountersChanged(nahiri, "loyalty", 10));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == nahiri), P0);
        Settle(game);

        var blade = Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Equipment"));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == blade.Id), P0);
        Settle(game);
        Assert.Equal(7, Characteristics.Of(game.State, game.Find("Test Bear")).Power);
    }

    [Fact]
    public void Arcane_lighthouse_strips_hexproof_from_the_opponents_creatures()
    {
        var game = Start();
        var hexed = Put(game, Bear with { Keywords = ["Hexproof"] }, P1);
        var light = Put(game, Cards.Named("Arcane Lighthouse"), P0);
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Assert.True(Characteristics.Of(game.State, game.State.Object(hexed)).HasKeyword("Hexproof"));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == light), P0);
        Settle(game);

        Assert.False(Characteristics.Of(game.State, game.State.Object(hexed)).HasKeyword("Hexproof"));
    }

    [Fact]
    public void Gonti_discounts_only_spells_you_dont_own()
    {
        var game = Start();
        Put(game, Cards.Named("Gonti, Canny Acquisitor"), P0);
        Put(game, Bear, P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 1));

        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell);
    }

    /// <summary>Every card of the unit comes in, sees a turn of each player go by with everything it offers taken, and nothing throws.</summary>
    [Theory]
    [MemberData(nameof(Permanents))]
    public void The_units_permanents_play_two_turns(string name)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new GreedyAgent(), new PassiveAgent(), 3);
        for (var n = 0; n < 8; n++)
            Put(game, Cards.Basic(new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" }[n % 5]), P0);
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Put(game, Bear, P1, Zone.Graveyard);
        var card = Put(game, Cards.Named(name), P0);
        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.NotNull(game.State.Object(card));
    }

    public static TheoryData<string> Permanents => [
        "Dimension X Pizzasaur", "Szarekh, the Silent King", "Izzet Chemister", "Broadside Bombardiers", "Ravenous Rotbelly", "Nihiloor", "Apothecary White",
        "Jared Carthalion, True Heir", "Davros, Dalek Creator", "Tymna the Weaver", "Minsc & Boo, Timeless Heroes", "Vial Smasher the Fierce", "Tifa, Martial Artist",
        "Wrenn and Six", "Daretti, Scrap Savant", "Lazotep Sliver", "Ulamog, the Defiler", "Zimone, Infinite Analyst", "Warrior's Resolve", "The Ever-Changing 'Dane",
        "Nesting Dragon", "Moira Brown, Guide Author", "Preston Garvey, Minuteman", "SOLDIER Military Program", "Krark, the Thumbless", "Cyclonus, the Saboteur // Cyclonus, Cybertronian Fighter",
        "The Ninth Doctor", "Captain N'ghathrod", "Faramir, Prince of Ithilien", "Shadow of the Second Sun"];
}
