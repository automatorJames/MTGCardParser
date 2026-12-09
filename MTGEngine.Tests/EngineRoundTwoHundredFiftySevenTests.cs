using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty-seven: override batch 152 — copy effects with exceptions (rule 707, layer 1). What a
/// copy's "except …" says is part of its copiable values (707.9b): it lasts exactly as long as the copy and a copy of the
/// copy has it too. Copy effects stack (a copy until end of turn over a clone leaves the clone's copy when it ends), and
/// one can last "until this aura leaves the battlefield" or "for as long as this equipment remains attached to it".
/// </summary>
public sealed class EngineRoundTwoHundredFiftySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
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

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static GameObject Obj(Game game, ObjectId id) => game.State.Object(id);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static string Name(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    /// <summary>"It becomes a copy of that creature until end of turn", with <paramref name="copier"/> the source.</summary>
    static void CopyUntilEndOfTurn(Game game, ObjectId copier, ObjectId original, params Effect[] exceptions) =>
        Interpreter.Execute(new BecomeCopy(new Self(), new Reference("#b", "that creature"), "Becomes", new UntilPhase(new PhaseRef("EndOfTurn")), exceptions.Length > 0 ? exceptions : null),
            new EffectContext(game, P0, copier, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Bindings: new() { ["#b"] = [TargetRef.Of(original)] }));

    static void EndTurn(Game game)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);
    }

    // --- Copiable values -----------------------------------------------------------------------------------------------

    [Fact]
    public void ACloneTakesThePrintedValuesNotCountersPumpsOrAuras()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(bear, 3, 3, ["Trample"], null)));
        var pacifism = Put(game, Cards.Named("Pacifism"), 1, Zone.Hand);
        game.MoveToZone(pacifism, Zone.Battlefield, P1, attachTo: bear);
        Assert.Equal(7, Traits(game, bear).Power);

        var clone = Put(game, Cards.Named("Clone"), 0);
        Settle(game);

        Assert.Equal("Bear", Name(game, clone));
        Assert.Equal(2, Traits(game, clone).Power);
        Assert.Equal(2, Traits(game, clone).Toughness);
        Assert.False(Traits(game, clone).HasKeyword("Trample"));
        Assert.Equal(0, Obj(game, clone).CountersOf("+1/+1"));
        Assert.Equal(bear, Obj(game, pacifism).AttachedTo);
        Assert.False(Traits(game, clone).Cant("Attack"));
        Assert.True(Traits(game, bear).Cant("Attack"));
    }

    [Fact]
    public void ACopyOfACopyHasWhatTheFirstCopyDiffersIn()
    {
        // Phantasmal Image is a copy "except it's an illusion … and it has '… sacrifice it'": a Clone copying the Image
        // copies the bear with those exceptions (707.9b), not the bear alone.
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var image = Put(game, Cards.Named("Phantasmal Image"), 0);
        Settle(game);
        Assert.Equal("Bear", Name(game, image));
        Assert.Contains("Illusion", Traits(game, image).Subtypes);

        game.Emit(new ZoneMoved(bear, Zone.Battlefield, Zone.Exile, P1));
        var clone = Put(game, Cards.Named("Clone"), 0);
        Settle(game);

        Assert.Equal("Bear", Name(game, clone));
        Assert.Contains("Illusion", Traits(game, clone).Subtypes);
        Assert.Contains(Traits(game, clone).Abilities, a => a is TriggeredAbility { Trigger: ObjectEvent { Events: ["BecomesTarget"] } });
    }

    [Fact]
    public void PhantasmalImageThatEntersAsItselfHasNoSacrificeTrigger()
    {
        // The given ability is part of the copy: declining to copy leaves a 0/0 illusion with no abilities, which dies.
        var game = Started(new EagerAgent(false));
        Put(game, Bear(), 1);
        var image = Put(game, Cards.Named("Phantasmal Image"), 0);

        Assert.Equal("Phantasmal Image", Name(game, image));
        Assert.DoesNotContain(Traits(game, image).Abilities, a => a is TriggeredAbility { Trigger: ObjectEvent { Events: ["BecomesTarget"] } });
    }

    [Fact]
    public void ACopyUntilEndOfTurnOverACloneLeavesTheClonesCopyWhenItEnds()
    {
        var game = Started();
        Put(game, Cards.Named("Serra Angel"), 1);
        var clone = Put(game, Cards.Named("Clone"), 0);
        Settle(game);
        Assert.Equal("Serra Angel", Name(game, clone));

        // As Cytoshape's "target creature becomes a copy of that creature until end of turn."
        var bear = Put(game, Bear(), 0);
        CopyUntilEndOfTurn(game, clone, bear);
        Assert.Equal("Bear", Name(game, clone));

        EndTurn(game);

        Assert.Equal("Serra Angel", Name(game, clone));
        Assert.Equal(Zone.Battlefield, Obj(game, clone).Zone);
        Assert.True(Traits(game, clone).HasKeyword("Flying"));
        Assert.Equal(Zone.Battlefield, Obj(game, bear).Zone);
    }

    [Fact]
    public void WhatACopyUntilEndOfTurnDiffersInEndsWithIt()
    {
        // Oko, the Ringleader: "oko becomes a copy of up to one target creature you control until end of turn, except he
        // has hexproof". The hexproof was an effect of its own that outlived the copy.
        var game = Started();
        var oko = Put(game, Cards.Named("Oko, the Ringleader"), 0);
        var bear = Put(game, Bear(), 0);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal("Bear", Name(game, oko));
        Assert.True(Traits(game, oko).HasKeyword("Hexproof"));
        Assert.False(Traits(game, bear).HasKeyword("Hexproof"));

        EndTurn(game);

        Assert.Equal("Oko, the Ringleader", Name(game, oko));
        Assert.False(Traits(game, oko).HasKeyword("Hexproof"));
    }

    [Fact]
    public void ACopyUntilTheAuraLeavesEndsWhenItLeaves()
    {
        // Secret Invasion: "enchanted creature becomes a copy of that creature until this aura leaves the battlefield".
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var angel = Put(game, Cards.Named("Serra Angel"), 1);
        var invasion = Put(game, Cards.Named("Secret Invasion"), 0, Zone.Hand);
        game.MoveToZone(invasion, Zone.Battlefield, P0, attachTo: bear);
        Settle(game);
        Assert.Equal(Zone.Exile, Obj(game, angel).Zone);
        Assert.Equal("Serra Angel", Name(game, bear));

        game.Destroy(invasion);
        Settle(game);

        Assert.Equal("Bear", Name(game, bear));
        Assert.Equal(Zone.Battlefield, Obj(game, angel).Zone);
    }

    [Fact]
    public void AnEquipmentsAttachTriggersAreAboutTheCreature()
    {
        // "Whenever this equipment becomes attached to a creature, tap that creature"; "… becomes unattached from a
        // permanent, destroy that permanent": the creature, not the equipment.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var blade = Put(game, Cards.Named("Enormous Energy Blade"), 0);
        var hook = Put(game, Cards.Named("Captain's Hook"), 0);
        Settle(game);

        game.Emit(new Attached(blade, bear));
        Settle(game);
        Assert.True(Obj(game, bear).Tapped);
        Assert.False(Obj(game, blade).Tapped);

        game.Emit(new Attached(hook, bear));
        game.Emit(new Attached(hook, null));
        Settle(game);
        Assert.Equal(Zone.Graveyard, Obj(game, bear).Zone);
        Assert.Equal(Zone.Battlefield, Obj(game, hook).Zone);
    }

    // --- Echoing Equation ----------------------------------------------------------------------------------------------

    [Fact]
    public void EchoingEquationMakesTheOthersNonlegendaryCopiesForTheTurn()
    {
        var game = Started();
        var isamaru = Put(game, Cards.Named("Isamaru, Hound of Konda"), 0);
        var bear = Put(game, Bear(), 0);
        var angel = Put(game, Cards.Named("Serra Angel"), 0);
        Flush(game);

        CastOnly(game, Cards.Named("Augmenter Pugilist // Echoing Equation").Back);
        Settle(game);

        // The legend rule doesn't apply: the copies aren't legendary; the chosen one still is.
        Assert.All([isamaru, bear, angel], id => Assert.Equal(Zone.Battlefield, Obj(game, id).Zone));
        Assert.All([bear, angel], id => Assert.Equal("Isamaru, Hound of Konda", Name(game, id)));
        Assert.All([bear, angel], id => Assert.DoesNotContain("Legendary", Traits(game, id).Supertypes));
        Assert.Contains("Legendary", Traits(game, isamaru).Supertypes);

        // A copy of one of them is a copy of a nonlegendary Isamaru, and stays one: its copy effect has no end.
        game.Emit(new ZoneMoved(isamaru, Zone.Battlefield, Zone.Exile, P0));
        var clone = Put(game, Cards.Named("Clone"), 0);
        Settle(game);
        Assert.Equal("Isamaru, Hound of Konda", Name(game, clone));
        Assert.DoesNotContain("Legendary", Traits(game, clone).Supertypes);

        EndTurn(game);

        Assert.Equal("Bear", Name(game, bear));
        Assert.Equal("Serra Angel", Name(game, angel));
        Assert.True(Traits(game, angel).HasKeyword("Flying"));
        Assert.Equal("Isamaru, Hound of Konda", Name(game, clone));
        Assert.DoesNotContain("Legendary", Traits(game, clone).Supertypes);
    }

    // --- Vesuvan Doppelganger ------------------------------------------------------------------------------------------

    [Fact]
    public void VesuvanDoppelgangerStaysBlueAndKeepsItsUpkeepAbility()
    {
        var game = Started();
        var angel = Put(game, Cards.Named("Serra Angel"), 1);
        var vesuvan = Put(game, Cards.Named("Vesuvan Doppelganger"), 0);
        Settle(game);

        Assert.Equal("Serra Angel", Name(game, vesuvan));
        Assert.Equal([Color.Blue], Traits(game, vesuvan).Colors);
        Assert.Equal(4, Traits(game, vesuvan).Power);
        Assert.True(Traits(game, vesuvan).HasKeyword("Flying"));

        // At the upkeep it becomes a copy of target creature, still blue and still with the ability.
        game.Emit(new ZoneMoved(angel, Zone.Battlefield, Zone.Exile, P1));
        var bear = Put(game, Bear(), 1);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal("Bear", Name(game, vesuvan));
        Assert.Equal([Color.Blue], Traits(game, vesuvan).Colors);
        Assert.False(Traits(game, vesuvan).HasKeyword("Flying"));
        Assert.Contains(Traits(game, vesuvan).Abilities, a => a is TriggeredAbility { Trigger: PhaseEvent { At.Phase: "Upkeep" } });

        // And again the next upkeep ("this ability" is the ability itself).
        game.Emit(new ZoneMoved(bear, Zone.Battlefield, Zone.Exile, P1));
        var elves = Put(game, Cards.Named("Llanowar Elves"), 1);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal("Llanowar Elves", Name(game, vesuvan));
        Assert.Equal([Color.Blue], Traits(game, vesuvan).Colors);
        Assert.Contains(Traits(game, vesuvan).Abilities, a => a is TriggeredAbility { Trigger: PhaseEvent { At.Phase: "Upkeep" } });

        // A clone of it copies the blue elves with the upkeep ability.
        game.Emit(new ZoneMoved(elves, Zone.Battlefield, Zone.Exile, P1));
        var clone = Put(game, Cards.Named("Clone"), 0);
        Settle(game);
        Assert.Equal("Llanowar Elves", Name(game, clone));
        Assert.Equal([Color.Blue], Traits(game, clone).Colors);
        Assert.Contains(Traits(game, clone).Abilities, a => a is TriggeredAbility { Trigger: PhaseEvent { At.Phase: "Upkeep" } });
    }

    // --- Moritte of the Frost ------------------------------------------------------------------------------------------

    [Fact]
    public void MoritteCopiesACreatureAsALegendarySnowChangelingWithTwoCounters()
    {
        var game = Started(second: new EagerAgent());
        var bear = Put(game, Bear(), 0);
        var moritte = Put(game, Cards.Named("Moritte of the Frost"), 0);
        Settle(game);

        Assert.Equal("Bear", Name(game, moritte));
        Assert.Equal(["Legendary", "Snow"], Traits(game, moritte).Supertypes.OrderBy(x => x));
        Assert.True(Traits(game, moritte).HasKeyword("Changeling"));
        Assert.Equal(2, Obj(game, moritte).CountersOf("+1/+1"));
        Assert.Equal(4, Traits(game, moritte).Power);
        Assert.Empty(Traits(game, bear).Supertypes);
        Assert.False(Traits(game, bear).HasKeyword("Changeling"));

        // A copy of Moritte has what Moritte's copy differs in, but not the counters it entered with.
        game.Emit(new ZoneMoved(bear, Zone.Battlefield, Zone.Exile, P0));
        var clone = Put(game, Cards.Named("Clone"), 1);
        Settle(game);
        Assert.Equal("Bear", Name(game, clone));
        Assert.Equal(["Legendary", "Snow"], Traits(game, clone).Supertypes.OrderBy(x => x));
        Assert.True(Traits(game, clone).HasKeyword("Changeling"));
        Assert.Equal(0, Obj(game, clone).CountersOf("+1/+1"));
        Assert.Equal(2, Traits(game, clone).Power);
    }

    [Fact]
    public void MoritteCopyingANoncreatureGetsNoCountersOrChangeling()
    {
        var game = Started();
        Put(game, Cards.Named("Glorious Anthem"), 0);
        var moritte = Put(game, Cards.Named("Moritte of the Frost"), 0);
        Settle(game);

        Assert.Equal("Glorious Anthem", Name(game, moritte));
        Assert.Equal(["Legendary", "Snow"], Traits(game, moritte).Supertypes.OrderBy(x => x));
        Assert.False(Traits(game, moritte).IsCreature);
        Assert.False(Traits(game, moritte).HasKeyword("Changeling"));
        Assert.Equal(0, Obj(game, moritte).CountersOf("+1/+1"));
    }

    // --- Superior Spider-Man -------------------------------------------------------------------------------------------

    [Fact]
    public void SuperiorSpiderManCopiesAGraveyardCreatureKeepingHisNameAndSize()
    {
        var game = Started(second: new EagerAgent());
        var angel = Put(game, Cards.Named("Serra Angel"), 1, Zone.Graveyard);
        var spider = Put(game, Cards.Named("Superior Spider-Man"), 0);
        Settle(game);

        Assert.Equal("Superior Spider-Man", Name(game, spider));
        Assert.Equal(4, Traits(game, spider).Power);
        Assert.Equal(4, Traits(game, spider).Toughness);
        Assert.True(Traits(game, spider).HasKeyword("Flying"));
        Assert.True(Traits(game, spider).HasKeyword("Vigilance"));
        Assert.Equal(["Angel", "Hero", "Human", "Spider"], Traits(game, spider).Subtypes.OrderBy(x => x));
        Assert.Equal([Color.White], Traits(game, spider).Colors);
        // Serra Angel isn't legendary, so neither is the copy.
        Assert.DoesNotContain("Legendary", Traits(game, spider).Supertypes);
        Assert.Equal(Zone.Exile, Obj(game, angel).Zone);

        // A clone of him has his name and size too.
        var clone = Put(game, Cards.Named("Clone"), 1);
        Settle(game);
        Assert.Equal("Superior Spider-Man", Name(game, clone));
        Assert.Equal(4, Traits(game, clone).Toughness);
        Assert.Contains("Spider", Traits(game, clone).Subtypes);
    }

    [Fact]
    public void SuperiorSpiderManWithNothingToCopyExilesNothing()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var spider = Put(game, Cards.Named("Superior Spider-Man"), 0);
        Settle(game);

        Assert.Equal("Superior Spider-Man", Name(game, spider));
        Assert.Contains("Legendary", Traits(game, spider).Supertypes);
        Assert.Equal(Zone.Battlefield, Obj(game, bear).Zone);
        Assert.Empty(game.State.InZone(Zone.Exile));
    }

    // --- Blade of Shared Souls and Assimilation Aegis ------------------------------------------------------------------

    [Fact]
    public void BladeOfSharedSoulsCopiesAnotherCreatureWhileItStaysAttached()
    {
        var game = Started();
        var angel = Put(game, Cards.Named("Serra Angel"), 0);
        var blade = Put(game, Cards.Named("Blade of Shared Souls"), 0);
        Settle(game);

        // For Mirrodin!: the rebel it's attached to becomes a copy of the angel (the rebel itself isn't "another").
        var rebel = Obj(game, blade).AttachedTo.Value;
        Assert.Equal("Serra Angel", Name(game, rebel));
        Assert.True(Traits(game, rebel).HasKeyword("Flying"));
        Assert.Equal("Serra Angel", Name(game, angel));

        // Moved to the bear: the rebel is a rebel again, the bear a copy.
        var bear = Put(game, Bear(), 0);
        game.Emit(new Attached(blade, bear));
        Settle(game);
        Assert.NotEqual("Serra Angel", Name(game, rebel));
        Assert.Equal(2, Traits(game, rebel).Power);
        Assert.Equal("Serra Angel", Name(game, bear));

        game.Destroy(blade);
        Settle(game);
        Assert.Equal("Bear", Name(game, bear));
    }

    [Fact]
    public void BladeOfSharedSoulsWithNoOtherCreatureCopiesNothing()
    {
        var game = Started();
        var blade = Put(game, Cards.Named("Blade of Shared Souls"), 0);
        Settle(game);

        var rebel = Obj(game, blade).AttachedTo.Value;
        Assert.Contains("Rebel", Traits(game, rebel).Subtypes);
        Assert.Equal(2, Traits(game, rebel).Power);
    }

    [Fact]
    public void AssimilationAegisMakesTheEquippedCreatureACopyOfTheExiledCard()
    {
        var game = Started();
        var angel = Put(game, Cards.Named("Serra Angel"), 1);
        var bear = Put(game, Bear(), 0);
        var aegis = Put(game, Cards.Named("Assimilation Aegis"), 0);
        Settle(game);
        Assert.Equal(Zone.Exile, Obj(game, angel).Zone);

        game.Emit(new Attached(aegis, bear));
        Settle(game);
        Assert.Equal("Serra Angel", Name(game, bear));
        Assert.Equal(4, Traits(game, bear).Power);

        // Unattached, it's itself; attached again, a copy again.
        game.Emit(new Attached(aegis, null));
        Settle(game);
        Assert.Equal("Bear", Name(game, bear));
        game.Emit(new Attached(aegis, bear));
        Settle(game);
        Assert.Equal("Serra Angel", Name(game, bear));

        // The aegis leaves: the angel comes back and the bear is a bear.
        game.Destroy(aegis);
        Settle(game);
        Assert.Equal("Bear", Name(game, bear));
        Assert.Equal(Zone.Battlefield, Obj(game, angel).Zone);
    }

    // --- Token copies --------------------------------------------------------------------------------------------------

    [Fact]
    public void ThousandFacedShadowCopiesAnotherAttackerWhenNinjutsuPutsItIn()
    {
        var game = Started();
        var angel = Put(game, Cards.Named("Serra Angel"), 0);
        game.Emit(new AttackersDeclared(P0, [angel]));
        var shadow = Put(game, Cards.Named("Thousand-Faced Shadow"), 0, Zone.Hand);

        Interpreter.Execute(new NinjutsuEnter(), new EffectContext(game, P0, shadow, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Settle(game);

        var token = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Equal("Serra Angel", token.Card.Name);
        Assert.True(token.Tapped);
        Assert.True(token.Attacking);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThousandFacedShadowMakesNoTokenUnlessItEntersFromTheHandAttacking(bool fromHand)
    {
        var game = Started();
        var angel = Put(game, Cards.Named("Serra Angel"), 0);
        game.Emit(new AttackersDeclared(P0, [angel]));
        // From the hand but not attacking; or attacking but put in from the graveyard.
        var shadow = Put(game, Cards.Named("Thousand-Faced Shadow"), 0, fromHand ? Zone.Hand : Zone.Graveyard);
        game.MoveToZone(shadow, Zone.Battlefield, P0, tapped: true);
        if (!fromHand)
            game.Emit(new EnteredAttacking(shadow));
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
    }

    [Fact]
    public void MarduSiegebreakerAttacksWithACopyOfTheExiledCardAndSacrificesIt()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var mardu = Put(game, Cards.Named("Mardu Siegebreaker"), 0);
        Settle(game);
        Assert.Equal(Zone.Exile, Obj(game, bear).Zone);

        game.Emit(new AttackersDeclared(P0, [mardu]));
        Settle(game);
        var token = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Equal("Bear", token.Card.Name);
        Assert.True(token.Tapped);
        Assert.True(token.Attacking);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
        Assert.Equal(Zone.Exile, Obj(game, bear).Zone);
    }

    // --- Mindlink Mech -------------------------------------------------------------------------------------------------

    [Fact]
    public void MindlinkMechBecomesAFlyingFourThreeCopyOfTheCreatureThatCrewedIt()
    {
        var game = Started();
        var mech = Put(game, Cards.Named("Mindlink Mech"), 0);
        var crew = Put(game, Cards.Vanilla("Elk", "{1}{G}", 3, 1, "Elk"), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mech), P0);
        Settle(game);

        Assert.Equal("Elk", Name(game, mech));
        Assert.Equal(4, Traits(game, mech).Power);
        Assert.Equal(3, Traits(game, mech).Toughness);
        Assert.True(Traits(game, mech).HasKeyword("Flying"));
        Assert.True(Traits(game, mech).IsCreature);
        Assert.Contains("Artifact", Traits(game, mech).Types);
        Assert.Equal(["Elk", "Vehicle"], Traits(game, mech).Subtypes.OrderBy(x => x));
        Assert.True(Obj(game, crew).Tapped);

        EndTurn(game);

        Assert.Equal("Mindlink Mech", Name(game, mech));
    }

    [Fact]
    public void MindlinkMechCrewedByALegendCopiesNothing()
    {
        var game = Started();
        var mech = Put(game, Cards.Named("Mindlink Mech"), 0);
        Put(game, Cards.Named("Isamaru, Hound of Konda"), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mech), P0);
        Settle(game);

        Assert.Equal("Mindlink Mech", Name(game, mech));
    }
}
