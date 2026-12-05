namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fourteen: what happened to an object, this turn and this way: "creatures that died
/// this way", "if this creature deals damage to you this way", "creatures that blocked or were blocked by it this
/// turn", "if this creature was cast this turn", "if it didn't enter the battlefield this turn", "if that creature
/// wasn't dealt damage this turn", "if it entered from your graveyard", "cards were put into exile this turn".
/// </summary>
public sealed class EngineRoundOneHundredFourteenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered (the other player's first), yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    /// <summary>Casts <paramref name="name"/> from the first player's hand with <paramref name="lands"/> of each of <paramref name="basics"/> to pay, and resolves it.</summary>
    static ObjectId Cast(Game game, string name, int lands, params string[] basics)
    {
        foreach (var basic in basics)
            for (var i = 0; i < lands; i++)
                Put(game, Cards.Basic(basic), 0);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell);
        game.Take(cast, P0);
        game.ResolveStack();
        return spell;
    }

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    [Fact]
    public void HellfireCountsTheCreaturesThatDiedThisWay()
    {
        // "Destroy all nonblack creatures. Hellfire deals x plus 3 damage to you, where x is the number of creatures that died this way."
        var game = Started();
        Put(game, Bear, 0);
        Put(game, Bear, 1);
        Put(game, Bear, 1);
        var shade = Put(game, Cards.Vanilla("Shade", "{1}{B}", 1, 1), 1);
        var life = game.P0().Life;
        Cast(game, "Hellfire", 5, "Swamp");
        Assert.Equal(Zone.Battlefield, game.State.Object(shade).Zone);
        Assert.Equal(life - 6, game.P0().Life);
    }

    [Fact]
    public void MoggInfestationGivesTwoGoblinsForEachCreatureThatDied()
    {
        // "Destroy all creatures target player controls. For each creature that died this way, that player creates two 1/1 red goblin creature tokens."
        var game = Started();
        Put(game, Bear, 1);
        Put(game, Bear, 1);
        var mine = Put(game, Bear, 0);
        Cast(game, "Mogg Infestation", 5, "Mountain");
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(4, game.BattlefieldOf(1).Count(x => x.IsToken && x.Card.Subtypes.Contains("Goblin")));
    }

    [Fact]
    public void KayasWrathGainsLifeForYourOwnCreaturesDestroyed()
    {
        // "Destroy all creatures. You gain life equal to the number of creatures you controlled that were destroyed this way."
        var game = Started();
        Put(game, Bear, 0);
        Put(game, Bear, 0);
        Put(game, Bear, 1);
        var life = game.P0().Life;
        Cast(game, "Kaya's Wrath", 2, "Plains", "Swamp");
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.IsCreature);
        Assert.Equal(life + 2, game.P0().Life);
    }

    [Fact]
    public void MinionOfLeshracIsTappedOnlyWhenItDealtItsDamage()
    {
        // "At the beginning of your upkeep, this creature deals 5 damage to you unless you sacrifice a creature other than this creature. If this creature deals damage to you this way, tap it."
        var game = Started();
        var minion = Put(game, Cards.Named("Minion of Leshrac"), 0);
        var life = game.P0().Life;
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(life - 5, game.P0().Life);
        Assert.True(game.State.Object(minion).Tapped);

        // With a creature to sacrifice there is no damage and it stays untapped.
        game.Untap(minion);
        var bear = Put(game, Bear, 0);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(life - 5, game.P0().Life);
        Assert.False(game.State.Object(minion).Tapped);
    }

    [Fact]
    public void VenomousBreathDestroysWhatBlockedOrWasBlockedByItsCreature()
    {
        // "Choose target creature. At this turn's next end of combat, destroy all creatures that blocked or were blocked by it this turn."
        var game = Started();
        var blocker = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 4), 1);
        var attacker = Put(game, Bear, 0);
        var home = Put(game, Bear, 0);
        Cast(game, "Venomous Breath", 4, "Forest");
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [attacker]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(blocker, attacker)]));
        Settle(game);
        game.Emit(new StepBegan(Step.EndCombat, P0));
        Settle(game);
        // The spell's creature is the other player's (the agent's first choice): what it blocked is destroyed.
        Assert.Equal(Zone.Graveyard, game.State.Object(attacker).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(blocker).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(home).Zone);
    }

    [Fact]
    public void RockJockeyAndLandsDontShareATurn()
    {
        // "You can't cast this spell if you've played a land this turn." "You can't play lands if this creature was cast this turn."
        var game = Started();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var jockey = Put(game, Cards.Named("Rock Jockey"), 0, Zone.Hand);
        Put(game, Cards.Basic("Mountain"), 0, Zone.Hand);
        Assert.Contains(game.LegalActions(P0), x => x is PlayLand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == jockey), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(jockey).Zone);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand);
    }

    [Fact]
    public void ThirstingAxeTakesItsCreatureUnlessItDealtCombatDamageToACreature()
    {
        // "At the beginning of your end step, if equipped creature didn't deal combat damage to a creature this turn, sacrifice it."
        var game = Started();
        var fought = Put(game, Bear, 0);
        var idle = Put(game, Bear, 0);
        var ox = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 4), 1);
        var axe = Put(game, Cards.Named("Thirsting Axe"), 0);
        var other = Put(game, Cards.Named("Thirsting Axe"), 0);
        game.Emit(new Attached(axe, fought));
        game.Emit(new Attached(other, idle));
        game.DealDamage(fought, TargetRef.Of(ox), 2, combat: true);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(fought).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(idle).Zone);
    }

    [Fact]
    public void ArchfiendsVesselBecomesADemonOnlyFromTheGraveyard()
    {
        // "When this creature enters, if it entered from your graveyard or you cast it from your graveyard, exile it. If you do, create a 5/5 black demon creature token with flying."
        var game = Started();
        var fromHand = Put(game, Cards.Named("Archfiend's Vessel"), 0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(fromHand).Zone);

        var buried = Put(game, Cards.Named("Archfiend's Vessel"), 0, Zone.Graveyard);
        game.MoveToZone(buried, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(buried).Zone);
        Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Demon"));
    }

    [Fact]
    public void PrizedAmalgamFollowsACreatureBackFromTheGraveyard()
    {
        // "Whenever a creature enters, if it entered from your graveyard or you cast it from your graveyard, return this card from your graveyard to the battlefield tapped at the beginning of the next end step."
        var game = Started();
        var amalgam = Put(game, Cards.Named("Prized Amalgam"), 0, Zone.Graveyard);
        Put(game, Bear, 0);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(amalgam).Zone);

        var buried = Put(game, Bear, 0, Zone.Graveyard);
        game.MoveToZone(buried, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(amalgam).Zone);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(amalgam).Zone);
        Assert.True(game.State.Object(amalgam).Tapped);
    }

    [Fact]
    public void FallersFaithfulDrawsOnlyForACreatureThatWasntDealtDamage()
    {
        // "When this creature enters, destroy up to one other target creature. If that creature wasn't dealt damage this turn, its controller draws two cards."
        var game = Started();
        Put(game, Bear, 1);
        var hand = game.P1().Hand.Count;
        Put(game, Cards.Named("Faller's Faithful"), 0);
        Settle(game);
        Assert.Equal(hand + 2, game.P1().Hand.Count);

        var hurt = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 4), 1);
        game.DealDamage(null, TargetRef.Of(hurt), 1, combat: false);
        Put(game, Cards.Named("Faller's Faithful"), 0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(hurt).Zone);
        Assert.Equal(hand + 2, game.P1().Hand.Count);
    }

    [Fact]
    public void CactuarStaysTheTurnItEntersAndReturnsTheNext()
    {
        // "At the beginning of your end step, if this creature didn't enter the battlefield this turn, return it to its owner's hand."
        var game = Started();
        var cactuar = Put(game, Cards.Named("Cactuar"), 0);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(cactuar).Zone);

        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal(Zone.Hand, game.State.Object(cactuar).Zone);
    }

    [Fact]
    public void BlitzballScoresOnlyAfterALegendaryCreatureConnects()
    {
        // "{t}, sacrifice this artifact: draw two cards. Activate only if an opponent was dealt combat damage by a legendary creature this turn."
        var game = Started();
        var ball = Put(game, Cards.Named("Blitzball"), 0);
        var bear = Put(game, Bear, 0);
        var legend = Put(game, Cards.Named("Olivia Voldaren"), 0);
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: true);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == ball);

        game.DealDamage(legend, TargetRef.Of(P1), 3, combat: true);
        Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == ball);
    }

    [Fact]
    public void EnnisGrowsWhenACardWasExiledThisTurn()
    {
        // "At the beginning of your end step, if one or more cards were put into exile this turn, put a +1/+1 counter on Ennis."
        var game = Started();
        var ennis = Put(game, Cards.Named("Ennis, Debate Moderator"), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(0, game.State.Object(ennis).CountersOf("+1/+1"));

        var card = Put(game, Bear, 1, Zone.Graveyard);
        game.MoveToZone(card, Zone.Exile, P1);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(1, game.State.Object(ennis).CountersOf("+1/+1"));
    }

    [Fact]
    public void BeastWithinGivesTheBeastToThePermanentsController()
    {
        // "Destroy target permanent. Its controller creates a 3/3 green beast creature token."
        var game = Started();
        var theirs = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 4), 1);
        Cast(game, "Beast Within", 3, "Forest");
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Single(game.BattlefieldOf(1), x => x.IsToken && x.Card.Subtypes.Contains("Beast"));
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Fact]
    public void HuntedHorrorGivesItsCentaursToAnOpponent()
    {
        // "When this creature enters, target opponent creates two 3/3 green centaur creature tokens with protection from black."
        var game = Started();
        Put(game, Cards.Named("Hunted Horror"), 0);
        Settle(game);
        Assert.Equal(2, game.BattlefieldOf(1).Count(x => x.IsToken && x.Card.Subtypes.Contains("Centaur")));
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Fact]
    public void AkroanHorseGivesEachOpponentASoldier()
    {
        // "At the beginning of your upkeep, each opponent creates a 1/1 white soldier creature token."
        var game = Started();
        Put(game, Cards.Named("Akroan Horse"), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, game.State.Battlefield.First(x => x.Card.Name == "Akroan Horse").Controller));
        Settle(game);
        var holder = game.State.Battlefield.First(x => x.Card.Name == "Akroan Horse").Controller;
        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Soldier") && x.Controller != holder);
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken && x.Controller == holder);
    }

    [Fact]
    public void GenesisChamberGivesAMyrToWhoeverTheCreatureIs()
    {
        // "Whenever a nontoken creature enters, if this artifact is untapped, that creature's controller creates a 1/1 colorless myr artifact creature token."
        var game = Started();
        Put(game, Cards.Named("Genesis Chamber"), 0);
        Put(game, Bear, 1);
        Settle(game);
        Assert.Single(game.BattlefieldOf(1), x => x.IsToken && x.Card.Subtypes.Contains("Myr"));
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
        {
            "Hellfire", "Mogg Infestation", "Reign of Terror", "Kaya's Wrath", "Hunting Wilds", "Minion of Leshrac", "Mishra's War Machine", "Gaze of the Gorgon", "Venomous Breath",
            "Glyph of Doom", "Rock Jockey", "Thirsting Axe", "Archfiend's Vessel", "Prized Amalgam", "Faller's Faithful", "Cactuar", "Blitzball", "Ennis, Debate Moderator", "Psychic Theft",
        })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
