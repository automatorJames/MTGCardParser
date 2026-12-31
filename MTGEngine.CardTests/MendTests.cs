namespace MTGEngine.CardTests;

/// <summary>Plays of cards that a mend could have broken: the orchestrator's, made as the agents' branches are merged.</summary>
public sealed class MendTests : CardPlay
{
    /// <summary>A trigger puts no counters on the new object its permanent has become (400.7), but it does on the one it returns itself.</summary>
    [Theory]
    [InlineData("Unstoppable Slasher", "stun", 2)]
    [InlineData("Otherworldly Escort", "charge", 4)]
    [InlineData("Infernal Vessel", "+1/+1", 2)]
    [InlineData("Bogardan Phoenix", "death", 1)]
    public void A_creature_that_brings_itself_back_has_its_counters(string name, string kind, int count)
    {
        var game = Start();
        var it = Enter(game, name);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, count), (In(game, it), Counters(game, it, kind)));
    }

    [Fact]
    public void Nine_Lives_Familiar_comes_back_with_one_counter_fewer()
    {
        var game = Start();
        var it = Cast(game, "Nine-Lives Familiar");
        var had = Counters(game, it, "revival");
        Dies(game, it);
        Begin(game, Step.End);
        Assert.True(had > 1);
        Assert.Equal((Zone.Battlefield, had - 1), (In(game, it), Counters(game, it, "revival")));
    }

    /// <summary>Blocks what it can in the first combat of the turn, and nothing after that.</summary>
    sealed class BlocksOnce : IDecisionMaker
    {
        readonly Do _rest = new();
        public int Combats;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseBlockers blockers ? new DecisionResponse(Blocks: Combats++ == 0 ? [.. blockers.LegalBlocks.Take(1)] : []) : _rest.Decide(state, decision);
    }

    /// <summary>Blocked in the first combat, unblocked in the one a card adds: there it deals its damage (parcel 056).</summary>
    [Fact]
    public void An_attacker_blocked_before_deals_its_damage_in_the_combat_Aurelia_adds()
    {
        var blocks = new BlocksOnce();
        var game = Start(null, blocks);
        Put(game, "Aurelia, the Warleader");
        var big = Put(game, Creature("Big", 5, 5), P0);
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        game.PlayTurn(P0);
        Assert.Equal(2, blocks.Combats);
        Assert.Equal([TargetRef.Of(wall), TargetRef.Of(P1)], game.Log.OfType<DamageDealt>().Where(x => x.Source == big).Select(x => x.Target));
        Assert.Equal(20 - 3 - 3 - 5, Life(game, P1));
    }

    [Fact]
    public void Storm_Fleet_Negotiator_flies()
    {
        var game = Start();
        var siren = Put(game, "Storm Fleet Negotiator");
        var bear = Put(game, Bear, P1);
        Fight(game, [siren], (bear, siren));
        Assert.Equal(20 - Now(game, siren).Power, Life(game, P1));
    }

    /// <summary>Answers each choice of targets with the next of its lists ("A|B").</summary>
    sealed class InTurn(params string[] wants) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants);
        readonly Do _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets && _wants.Count > 0 ? new Do(_wants.Dequeue(), few: true).Decide(state, decision) : _rest.Decide(state, decision);
    }

    // Two lines of a spell that each say "target" have a target each (parcel 038): the cards of that shape no parcel holds.
    [Fact]
    public void Dissection_Practice_strengthens_one_creature_and_weakens_another()
    {
        var game = Start(new InTurn("P1", "Mine", "Foe"));
        var (mine, foe) = (Put(game, Creature("Mine", 3, 3), P0), Put(game, Creature("Foe", 3, 3), P1));
        Cast(game, "Dissection Practice");
        Assert.Equal((21, 19, "4/4", "2/2"), (Life(game), Life(game, P1), PT(game, mine), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("3/3", "3/3"), (PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData("P0", "4/2", "2/2")]
    [InlineData("P1", "2/2", "4/2")]
    public void How_to_Start_a_Riot_gives_menace_to_one_and_power_to_a_players_creatures(string player, string mine, string foe)
    {
        var game = Start(new InTurn("Mine", player));
        var (one, other) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));
        Cast(game, "How to Start a Riot");
        Assert.Equal((true, false), (Has(game, one, "Menace"), Has(game, other, "Menace")));
        Assert.Equal((mine, foe), (PT(game, one), PT(game, other)));
    }

    [Fact]
    public void Render_Speechless_takes_a_nonland_card_and_puts_two_counters_on_a_creature()
    {
        var game = Start(new InTurn("P1", "Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        var (land, bear) = (Put(game, "Forest", P1, Zone.Hand), Put(game, Bear, P1, Zone.Hand));
        Cast(game, "Render Speechless");
        Assert.Equal((Zone.Hand, Zone.Graveyard, 2), (In(game, land), In(game, bear), Counters(game, mine)));
    }

    [Fact]
    public void Kataras_Reversal_counters_spells_and_untaps_permanents()
    {
        var game = Start(new InTurn("Shock|Lightning Bolt", "Mine|Sol Ring"));
        var (mine, ring, other) = (Put(game, Creature("Mine"), P0), Put(game, "Sol Ring"), Put(game, Creature("Other"), P0));
        foreach (var x in new[] { mine, ring, other })
            game.Emit(new Tapped(x));
        var (shock, bolt) = (Cast(game, "Shock", P1, settle: false), Cast(game, "Lightning Bolt", P1, settle: false));
        Cast(game, "Katara's Reversal");
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Assert.Equal("Graveyard,Graveyard", Zones(game, shock, bolt));
        Assert.Equal((false, false, true), (Tapped(game, mine), Tapped(game, ring), Tapped(game, other)));
    }

    /// <summary>X is as much as can be paid, also beyond 30, where the search for it had stopped.</summary>
    [Theory]
    [InlineData(29)]
    [InlineData(30)]
    [InlineData(31)]
    [InlineData(47)]
    [InlineData(60)]
    [InlineData(130)]
    public void X_is_as_large_as_the_mana_allows(int x)
    {
        var game = Start(new Do("P1"));
        game.Emit(new LifeChanged(P1, 200, "setup"));
        var card = Put(game, "Blaze", P0, Zone.Hand);
        Pool(game, "{R}{" + x + "}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(c => c.Card == card), P0);
        Settle(game);
        Assert.Equal(220 - x, Life(game, P1));
    }

    /// <summary>What costs the mana value of the exiled card can't be used while there's none, and looking whether it can takes no time.</summary>
    [Fact]
    public void A_cost_that_cant_be_paid_is_seen_at_once()
    {
        var game = Start();
        var portal = Put(game, "Prototype Portal");
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == portal);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 20; i++)
            _ = game.LegalActions(P0).ToList();
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 20_000_000);
    }
}
