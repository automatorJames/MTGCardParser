namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty-five: reminder text. The engine guessed which of a line's abilities were its
/// reminder: it took the sentences after a keyword action for one ("you lose 2 life" after "scry 2, then draw two
/// cards", "activate only as a sorcery" after "discover 4"), and kept the reminder of a keyword a token or a granted
/// ability has as an ability of the card (a creature that makes a token with decayed was sacrificed for attacking).
/// The lowering now says which abilities came from text in parentheses, and exactly those go.
/// </summary>
public sealed class EngineRoundOneHundredTwentyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority.</summary>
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

    /// <summary>Attacks with all it has; otherwise as the eager agent.</summary>
    sealed class AttackingAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                ChooseAction => DecisionResponse.Pass,
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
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

    static Game Started(bool attacking = false)
    {
        IDecisionMaker first = attacking ? new AttackingAgent() : new EagerAgent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first, new EagerAgent(), 0);
        if (!attacking)
            game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Lands(Game game, string basic, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), 0);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    /// <summary>A spell in the first player's hand with lands to pay for it, cast and resolved.</summary>
    static ObjectId Cast(Game game, string name, int lands, params string[] basics)
    {
        foreach (var basic in basics)
            Lands(game, basic, lands);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.ResolveStack();
        Settle(game);
        return spell;
    }

    static bool Offered(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Fact]
    public void ReadTheBonesCostsTwoLife()
    {
        // "Scry 2, then draw two cards. You lose 2 life. (To scry 2, …)": the life went with the reminder.
        var game = Started();
        Cast(game, "Read the Bones", 3, "Swamp");
        Assert.Equal(2, game.Log.OfType<Drew>().Count());
        Assert.Equal(18, game.P0().Life);
    }

    [Fact]
    public void NotionRainDealsTwoToItsCaster()
    {
        // "Surveil 2, then draw two cards. Notion Rain deals 2 damage to you. (To surveil 2, …)"
        var game = Started();
        Cast(game, "Notion Rain", 2, "Swamp", "Island");
        Assert.Equal(2, game.Log.OfType<Drew>().Count());
        Assert.Equal(18, game.P0().Life);
    }

    [Fact]
    public void RootbornDefensesGivesIndestructible()
    {
        // "Populate. Creatures you control gain indestructible until end of turn. (To populate, …)"
        var game = Started();
        var bear = Put(game, Bear, 0);
        Cast(game, "Rootborn Defenses", 3, "Plains");
        Assert.True(Traits(game, bear).HasKeyword("Indestructible"));
    }

    [Fact]
    public void PantherPounceGivesItsBonus()
    {
        // "Target player investigates. Target creature gets +1/+0 and gains flying until end of turn. Untap it. (To investigate, …)"
        var game = Started();
        var ox = Put(game, Ox, 1);
        Cast(game, "Panther Pounce", 1, "Plains");
        Assert.Equal(3, Traits(game, ox).Power);
        Assert.True(Traits(game, ox).HasKeyword("Flying"));
        Assert.Single(game.State.Battlefield, x => x.IsToken);
    }

    [Fact]
    public void SeekerOfSunlightExploresOnlyAsASorcery()
    {
        // "{2}{g}: this creature explores. Activate only as a sorcery. (Reveal the top card of your library. …)"
        var game = Started();
        var seeker = Put(game, Cards.Named("Seeker of Sunlight"), 0);
        Lands(game, "Forest", 3);
        Assert.True(Offered(game, seeker));
        game.Emit(new StepBegan(Step.End, P0));
        Assert.False(Offered(game, seeker));
    }

    [Fact]
    public void HomicideInvestigatorTriggersOnceATurn()
    {
        // "Whenever one or more nontoken creatures you control die, investigate. This ability triggers only once each turn. (Create a clue token. …)"
        var game = Started();
        Put(game, Cards.Named("Homicide Investigator"), 0);
        foreach (var bear in new[] { Put(game, Bear, 0), Put(game, Bear, 0) })
        {
            game.MoveToZone(bear, Zone.Graveyard);
            Settle(game);
        }
        Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Fact]
    public void PteramanderAdaptsForLessWithSpellsInTheGraveyard()
    {
        // "{7}{u}: adapt 4. This ability costs {1} less to activate for each instant and sorcery card in your graveyard. (If this creature has no +1/+1 counters on it, …)"
        var game = Started();
        var pteramander = Put(game, Cards.Named("Pteramander"), 0);
        Lands(game, "Island", 6);
        Assert.False(Offered(game, pteramander));
        Put(game, Cards.Named("Read the Bones"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Notion Rain"), 0, Zone.Graveyard);
        Assert.True(Offered(game, pteramander));
        Activate(game, pteramander);
        Assert.Equal(4, game.State.Object(pteramander).CountersOf("+1/+1"));
    }

    [Fact]
    public void ACreatureThatMakesADecayedTokenIsNotDecayedItself()
    {
        // "When this creature enters, create a 2/2 black zombie creature token with decayed. (It can't block. When it attacks, sacrifice it at end of combat.)"
        var game = Started(attacking: true);
        var abomination = Put(game, Cards.Named("Falcon Abomination"), 0);
        Settle(game);
        var token = game.BattlefieldOf(0).Single(x => x.IsToken).Id;
        game.PlayTurn(P0);
        // Both attacked: the token was sacrificed at end of combat, and the creature that made it was not.
        Assert.Equal(20 - 2 - game.State.Object(abomination).Card.Power, game.P1().Life);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == token);
        Assert.Equal(Zone.Battlefield, game.State.Object(abomination).Zone);
    }

    [Fact]
    public void HobblingZombieSurvivesItsOwnAttack()
    {
        // "When this creature dies, create a 2/2 black zombie creature token with decayed. (…)"
        var game = Started(attacking: true);
        var zombie = Put(game, Cards.Named("Hobbling Zombie"), 0);
        game.PlayTurn(P0);
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(Zone.Battlefield, game.State.Object(zombie).Zone);
    }

    [Fact]
    public void SnapcasterMageGivesFlashbackAndStays()
    {
        // "When this creature enters, target instant or sorcery card in your graveyard gains flashback until end of turn. The flashback cost is equal to its mana cost. (You may cast that card from your graveyard for its flashback cost. Then exile it.)"
        var game = Started();
        var bones = Put(game, Cards.Named("Read the Bones"), 0, Zone.Graveyard);
        Lands(game, "Swamp", 3);
        var mage = Put(game, Cards.Named("Snapcaster Mage"), 0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(mage).Zone);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bones), P0);
        game.ResolveStack();
        Assert.Equal(18, game.P0().Life);
        Assert.Equal(Zone.Exile, game.State.Object(bones).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(mage).Zone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChiefEngineerLetsCreaturesPayForArtifactSpells(bool engineer)
    {
        // "Artifact spells you cast have convoke. (Your creatures can help cast those spells. …)": the reminder was what gave it.
        var game = Started();
        if (engineer)
            Put(game, Cards.Named("Chief Engineer"), 0);
        else
            Put(game, Bear, 0);
        Put(game, Bear, 0);
        Put(game, Bear, 0);
        var golem = Put(game, Cards.Vanilla("Golem", "{3}", 3, 3) with { Types = ["Artifact", "Creature"] }, 0, Zone.Hand);
        Assert.Equal(engineer, CanCast(game, golem));
        // What isn't an artifact gets no help.
        var cub = Put(game, Cards.Vanilla("Cub", "{1}", 1, 1), 0, Zone.Hand);
        Assert.False(CanCast(game, cub));
        if (!engineer)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == golem), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(golem).Zone);
    }

    [Fact]
    public void AnExhaustAbilityIsActivatedOnce()
    {
        // "Exhaust — waterbend {3}: this vehicle becomes an artifact creature. Put three +1/+1 counters on it. (… Activate each exhaust ability only once.)"
        var game = Started();
        var submersible = Put(game, Cards.Named("Invasion Submersible"), 0);
        Settle(game);
        Lands(game, "Island", 6);
        Assert.True(Offered(game, submersible));
        Activate(game, submersible);
        Assert.Equal(3, game.State.Object(submersible).CountersOf("+1/+1"));
        Assert.False(Offered(game, submersible));
    }

    [Theory]
    [InlineData("Island", 3, true)]
    [InlineData("Island", 2, false)]
    [InlineData("Mountain", 6, true)]
    [InlineData("Mountain", 5, false)]
    public void TwoOrABlueForEachSymbol(string basic, int lands, bool castable)
    {
        // "({2/u} can be paid with any two mana or with {u}. This card's mana value is 6.)": the reminder was the card's only blocker.
        var game = Started();
        Lands(game, basic, lands);
        var advice = Put(game, Cards.Named("Advice from the Fae"), 0, Zone.Hand);
        Assert.Equal(6, game.State.Object(advice).Card.ManaCost.ManaValue);
        Assert.Equal(castable, CanCast(game, advice));
    }

    [Fact]
    public void AKeywordActionAfterATriggersFirstSentenceIsPartOfIt()
    {
        // "Whenever you cast a spell that targets a creature you control, put a +1/+1 counter on Colleen Wing. Scry 1. (…)": the scry was a line of its own, which on a permanent is nothing.
        var trigger = Assert.Single(Cards.Named("Colleen Wing, Street Samurai").Abilities.OfType<TriggeredAbility>());
        var steps = Assert.IsType<Sequence>(trigger.Effect).Steps;
        Assert.IsType<PutCounters>(steps[0]);
        Assert.Equal("Scry", Assert.IsType<KeywordAction>(steps[^1]).Actions[0].Keyword);
    }

    [Fact]
    public void StoneDocentSurveilsAndOnlyAsASorcery()
    {
        // "{w}, exile this card from your graveyard: you gain 2 life. Surveil 1. Activate only as a sorcery. (Look at the top card of your library. You may put it into your graveyard.)"
        var game = Started();
        var docent = Put(game, Cards.Named("Stone Docent"), 0, Zone.Graveyard);
        Lands(game, "Plains", 1);
        game.Emit(new StepBegan(Step.End, P0));
        Assert.False(Offered(game, docent));
        game.Emit(new StepBegan(Step.Main1, P0));
        Activate(game, docent);
        Assert.Equal(22, game.P0().Life);
        Assert.Equal(Zone.Exile, game.State.Object(docent).Zone);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Read the Bones", "Notion Rain", "Rootborn Defenses", "Panther Pounce", "Seeker of Sunlight", "Homicide Investigator", "Pteramander", "Falcon Abomination",
                     "Hobbling Zombie", "Snapcaster Mage", "Chief Engineer", "Invasion Submersible", "Advice from the Fae", "Mission Briefing", "Stone Docent", "Colleen Wing, Street Samurai",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
