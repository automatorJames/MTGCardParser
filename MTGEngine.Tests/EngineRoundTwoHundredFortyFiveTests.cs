using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty-five: override batch 140 — damage prevention, redirection and targeting
/// permissions. "The next time a source of your choice would deal damage to you this turn, prevent half that damage,
/// rounded down"; "this aura deals 2 damage to that player. Prevent x of that damage, where x is the amount of mana that
/// player paid this way"; "the next time damage would be dealt to this creature and/or you this turn, that damage is dealt
/// to any target instead", a shield that meets the whole of one damage event; "can be the target of spells and abilities
/// … as though it didn't have hexproof / shroud"; and "can't be countered by blue or black spells this turn".
/// </summary>
public sealed class EngineRoundTwoHundredFortyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the number it's told (or the largest), the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int? number = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static void Lands(Game game, int player, string basic, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), player);
    }

    static ObjectId CastOnly(Game game, CardDefinition card, int player = 0)
    {
        var spell = Put(game, card, player, Zone.Hand);
        game.Take(game.LegalActions(new PlayerId(player)).OfType<CastSpell>().First(x => x.Card == spell), new PlayerId(player));
        return spell;
    }

    static bool Offered(Game game, PlayerId player, ObjectId spell) =>
        game.LegalActions(player).OfType<CastSpell>().Any(x => x.Card == spell);

    /// <summary>Activates the first ability of <paramref name="source"/> and resolves it.</summary>
    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        game.ResolveStack();
    }

    static CardDefinition Bear() => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static CardDefinition Giant() => Cards.Vanilla("Giant", "{4}{R}", 5, 5);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    // --- Prevent half that damage -------------------------------------------------------------------------------------

    [Theory]
    [InlineData(5, 3)]
    [InlineData(4, 2)]
    [InlineData(7, 4)]
    public void DarkSpherePreventsHalfTheChosenSourcesNextDamageRoundedDown(int dealt, int taken)
    {
        // "{t}, sacrifice this artifact: the next time a source of your choice would deal damage to you this turn, prevent
        // half that damage, rounded down."
        var game = Started();
        var sphere = Put(game, Cards.Named("Dark Sphere"), 0);
        var giant = Put(game, Giant(), 1);
        Activate(game, sphere);
        Assert.Equal(Zone.Graveyard, Where(game, sphere));

        game.DealDamage(giant, TargetRef.Of(P0), dealt, combat: false);
        Assert.Equal(20 - taken, Life(game, P0));
        // Only the next time: the source's damage after that is all dealt.
        game.DealDamage(giant, TargetRef.Of(P0), dealt, combat: false);
        Assert.Equal(20 - taken - dealt, Life(game, P0));
        Assert.Empty(game.State.ShieldList);
    }

    [Fact]
    public void DarkSphereIsSpentOnOneDamageAndIgnoresOtherSources()
    {
        var game = Started();
        var sphere = Put(game, Cards.Named("Dark Sphere"), 0);
        var giant = Put(game, Giant(), 1);
        var mine = Put(game, Bear(), 0);
        Activate(game, sphere);

        // Another source's damage isn't the chosen source's.
        game.DealDamage(mine, TargetRef.Of(P0), 4, combat: false);
        Assert.Equal(16, Life(game, P0));
        // Half of 1, rounded down, is none of it; and that was the next time.
        game.DealDamage(giant, TargetRef.Of(P0), 1, combat: false);
        Assert.Equal(15, Life(game, P0));
        game.DealDamage(giant, TargetRef.Of(P0), 4, combat: false);
        Assert.Equal(11, Life(game, P0));
    }

    // --- Prevent x of that damage --------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0, 18)]
    [InlineData(1, 19)]
    [InlineData(2, 20)]
    [InlineData(3, 20)]
    public void ErrantMinionDealsTwoLessWhatItsVictimPays(int paid, int life)
    {
        // "At the beginning of the upkeep of enchanted creature's controller, that player may pay any amount of mana. This
        // aura deals 2 damage to that player. Prevent x of that damage, where x is the amount of mana that player paid this way."
        var game = Started(second: new EagerAgent(false, paid));
        var bear = Put(game, Bear(), 1);
        var minion = Put(game, Cards.Named("Errant Minion"), 0);
        game.Emit(new Attached(minion, bear));
        Lands(game, 1, "Plains", 3);
        Lands(game, 0, "Forest", 3);

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(life, Life(game, P1));
        // The enchanted creature's controller paid, not the aura's.
        Assert.Equal(paid, game.State.Battlefield.Count(x => x.Controller == P1 && x.Tapped));
        Assert.Equal(0, game.State.Battlefield.Count(x => x.Controller == P0 && x.Tapped));
        Assert.Equal(20, Life(game, P0));
        // Overpaying leaves no shield behind: later damage from the aura is all dealt.
        Assert.Empty(game.State.ShieldList);
        game.DealDamage(minion, TargetRef.Of(P1), 2, combat: false);
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void ErrantMinionWaitsForItsVictimsUpkeep()
    {
        var game = Started(second: new EagerAgent(false, 0));
        var bear = Put(game, Bear(), 1);
        var minion = Put(game, Cards.Named("Errant Minion"), 0);
        game.Emit(new Attached(minion, bear));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(20, Life(game, P1));
        Assert.Equal(20, Life(game, P0));
    }

    [Fact]
    public void PowerLeakIsPreventedOnlyAsFarAsPaid()
    {
        // "At the beginning of the upkeep of enchanted enchantment's controller, that player may pay any amount of mana. …"
        var game = Started(second: new EagerAgent(false, 1));
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 1);
        var leak = Put(game, Cards.Named("Power Leak"), 0);
        game.Emit(new Attached(leak, anthem));
        Lands(game, 1, "Plains", 2);

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(19, Life(game, P1));
        Assert.Single(game.State.Battlefield, x => x.Controller == P1 && x.Tapped);
    }

    // --- The next time damage would be dealt to this creature and/or you -----------------------------------------------

    [Fact]
    public void GlarecasterSendsTheWholeNextDamageEventToItsTarget()
    {
        // "{5}{w}: the next time damage would be dealt to this creature and/or you this turn, that damage is dealt to any
        // target instead." Damage dealt to both at once is one event: all of it goes.
        var game = Started();
        var glarecaster = Put(game, Cards.Named("Glarecaster"), 0);
        Lands(game, 0, "Plains", 6);
        var land = Put(game, Cards.Basic("Mountain"), 1);
        Activate(game, glarecaster);

        using (game.DamageEvent())
        {
            game.DealDamage(land, TargetRef.Of(glarecaster), 2, combat: false);
            game.DealDamage(land, TargetRef.Of(P0), 3, combat: false);
        }

        Assert.Equal(0, game.State.Object(glarecaster).Damage);
        Assert.Equal(20, Life(game, P0));
        Assert.Equal(15, Life(game, P1));
        // That was the next time: the damage after it is dealt where it was going.
        game.DealDamage(land, TargetRef.Of(P0), 3, combat: false);
        Assert.Equal(17, Life(game, P0));
        Assert.Equal(15, Life(game, P1));
        Assert.Empty(game.State.ShieldList);
    }

    [Fact]
    public void GlarecasterRedirectsAHurricaneHittingItAndYou()
    {
        // "Hurricane deals x damage to each creature with flying and each player": to the Glarecaster and its controller at
        // once, both redirected to the opponent, who also takes their own.
        var game = Started(new EagerAgent(number: 2));
        var glarecaster = Put(game, Cards.Named("Glarecaster"), 0);
        Lands(game, 0, "Plains", 6);
        Activate(game, glarecaster);
        Lands(game, 0, "Forest", 3);

        CastOnly(game, Cards.Named("Hurricane"));
        Settle(game);

        Assert.Equal(0, game.State.Object(glarecaster).Damage);
        Assert.Equal(20, Life(game, P0));
        Assert.Equal(14, Life(game, P1));
    }

    // --- As though it didn't have hexproof / shroud -------------------------------------------------------------------

    [Fact]
    public void GlaringSpotlightLetsItsControllerTargetHexproofCreatures()
    {
        // "Creatures your opponents control with hexproof can be the targets of spells and abilities you control as though
        // they didn't have hexproof."
        var game = Started();
        var scout = Put(game, Cards.Named("Gladecover Scout"), 1);
        Lands(game, 0, "Swamp", 2);
        var blade = Put(game, Cards.Named("Doom Blade"), 0, Zone.Hand);
        Assert.False(Offered(game, P0, blade));

        Put(game, Cards.Named("Glaring Spotlight"), 0);
        Assert.True(Offered(game, P0, blade));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == blade), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, Where(game, scout));
    }

    [Fact]
    public void GlaringSpotlightHelpsOnlyItsControllerAndNotAgainstShroud()
    {
        var game = Started();
        Put(game, Cards.Named("Gladecover Scout"), 1);
        Lands(game, 0, "Swamp", 2);
        var blade = Put(game, Cards.Named("Doom Blade"), 0, Zone.Hand);
        // The opponent's Spotlight is for the opponent.
        Put(game, Cards.Named("Glaring Spotlight"), 1);
        Assert.False(Offered(game, P0, blade));

        // Shroud isn't hexproof.
        var other = Started();
        Put(other, Cards.Named("Autumn Willow"), 1);
        Put(other, Cards.Named("Glaring Spotlight"), 0);
        Lands(other, 0, "Swamp", 2);
        var otherBlade = Put(other, Cards.Named("Doom Blade"), 0, Zone.Hand);
        Assert.False(Offered(other, P0, otherBlade));
    }

    [Fact]
    public void AutumnWillowCanBeTargetedByTheChosenPlayerOnly()
    {
        // "{g}: until end of turn, this creature can be the target of spells and abilities controlled by target player as
        // though it didn't have shroud." The eager agent names the opponent.
        var game = Started();
        var willow = Put(game, Cards.Named("Autumn Willow"), 0);
        Lands(game, 0, "Forest", 2);
        Lands(game, 1, "Swamp", 2);
        var blade = Put(game, Cards.Named("Doom Blade"), 1, Zone.Hand);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        Assert.False(Offered(game, P1, blade));

        Activate(game, willow);

        Assert.True(Offered(game, P1, blade));
        // Its own controller wasn't named.
        Assert.False(Offered(game, P0, growth));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == blade), P1);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, Where(game, willow));
    }

    // --- Can't be countered by blue or black spells --------------------------------------------------------------------

    [Theory]
    [InlineData("Counterspell", false)]
    [InlineData("Lapse of Certainty", true)]
    public void AutumnsVeilKeepsLaterSpellsFromBlueAndBlackCounters(string counter, bool countered)
    {
        // "Spells you control can't be countered by blue or black spells this turn": a blue counterspell fails, a white one doesn't.
        var game = Started();
        Flush(game);
        CastOnly(game, Cards.Named("Autumn's Veil"));
        Settle(game);
        var bear = CastOnly(game, Bear());
        Flush(game, 1);
        CastOnly(game, Cards.Named(counter), 1);
        Settle(game);

        Assert.Equal(countered ? Zone.Library : Zone.Battlefield, Where(game, bear));
    }

    [Fact]
    public void AutumnsVeilKeepsBlueAndBlackSpellsOffYourCreatures()
    {
        // "… and creatures you control can't be the targets of blue or black spells this turn."
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Lands(game, 1, "Swamp", 2);
        Lands(game, 1, "Mountain", 1);
        var blade = Put(game, Cards.Named("Doom Blade"), 1, Zone.Hand);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        Assert.True(Offered(game, P1, blade));
        Flush(game);
        CastOnly(game, Cards.Named("Autumn's Veil"));
        Settle(game);

        Assert.False(Offered(game, P1, blade));
        Assert.True(Offered(game, P1, bolt));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Dark Sphere", "Errant Minion", "Power Leak", "Glarecaster", "Glaring Spotlight", "Autumn Willow", "Autumn's Veil" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
