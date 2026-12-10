using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy-nine (batch 174): correctness leads 7 — "the rest" after a plain Reveal
/// (Beast Hunt), copy-token entry replacements and "was embalmed" (Vizier of Many Faces), battlefield-or-graveyard
/// target spans (Taskmaster, Mercenary Mimic), any-number Aura choices (Bruna, Light of Alabaster), draw causes
/// (Unpredictable Cyclone), player-only vs global attack limits (Crawlspace / Silent Arbiter), per-creature cleanup
/// delayed triggers (Bounty of the Hunt), chosen creatures across turns (Oracle en-Vec), and AttachedAsItLeft
/// (Murderous Spoils, Rhuk, Hexgold Nabber), plus real Battle Defense values from the Magic database.
/// </summary>
public sealed class EngineRoundTwoHundredSeventyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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

    sealed class ScriptAgent : IDecisionMaker
    {
        public Func<GameState, ChooseTargets, DecisionResponse> OnTargets { get; set; }
        public (ObjectId Attacker, TargetRef At)[] AttackAt { get; set; } = [];
        public bool Yes { get; set; } = true;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when OnTargets is not null => OnTargets(state, targets),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                ChooseAttackers => new DecisionResponse(Objects: [], Attacks: [.. AttackAt]),
                YesNo => new DecisionResponse(Yes: Yes),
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
            game.Emit(new ManaAdded(new PlayerId(player), color, 6));
    }

    static CardDefinition Bear(string name = "Bear", int power = 2, int toughness = 2) => Cards.Vanilla(name, "{1}{G}", power, toughness);

    static CardDefinition Walker(int loyalty, string name = "Walker") =>
        new(name, ManaCost.Parse("{3}"), [], ["Planeswalker"], ["Test"], null, null, loyalty, [], [], []);

    static ImmutableDictionary<ObjectId, TargetRef> Declared(Game game) =>
        game.State.ThisTurnEventList.OfType<AttackersDeclared>().SelectMany(x => x.Targets ?? ImmutableDictionary<ObjectId, TargetRef>.Empty).ToImmutableDictionary();

    // ---- 1. Real battle Defense populated from Magic database ----

    [Fact]
    public void InvasionOfDominariaCarriesDatabaseDefenseAndEntersWithFiveCounters()
    {
        var game = Started();
        var invasion = Cards.Named("Invasion of Dominaria // Serra Faithkeeper");
        Assert.Equal(5, invasion.Defense);

        var id = Put(game, invasion, 0);
        Assert.Equal(5, game.State.Object(id).CountersOf(Game.DefenseCounter));
        Assert.Equal(P1, Game.ProtectorOf(game.State.Object(id)));
    }

    // ---- 2. Beast Hunt: Quantifier.Rest after plain Reveal ----

    [Fact]
    public void BeastHuntPutsCreaturesIntoHandAndRestIntoGraveyard()
    {
        var game = Started();
        Flush(game);
        var land1 = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var bear = Put(game, Bear("Grizzly"), 0, Zone.Library);
        var land2 = Put(game, Cards.Basic("Island"), 0, Zone.Library);

        var hunt = Put(game, Cards.Named("Beast Hunt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == hunt), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(land1).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(land2).Zone);
    }

    [Fact]
    public void BeastHuntWithNoCreaturesPutsAllThreeRevealedIntoGraveyard()
    {
        var game = Started();
        Flush(game);
        var land1 = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var land2 = Put(game, Cards.Basic("Island"), 0, Zone.Library);
        var land3 = Put(game, Cards.Basic("Plains"), 0, Zone.Library);

        var hunt = Put(game, Cards.Named("Beast Hunt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == hunt), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(land1).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(land2).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(land3).Zone);
    }

    // ---- 3. Vizier of Many Faces: copy-token entry replacements & Embalmed ----

    [Fact]
    public void VizierOfManyFacesEmbalmedCopiesCreatureAsWhiteZombieWithNoManaCost()
    {
        var bear = Bear("Runeclaw Bear", 2, 2);
        var p0 = new ScriptAgent
        {
            Yes = true,
            OnTargets = (s, t) => DecisionResponse.Of(t.Candidates.Where(c => c.IsObject && s.Object(c.Object.Value)?.Card.Name == "Runeclaw Bear").Take(1)),
        };
        var game = Started(p0);
        Flush(game);
        Put(game, bear, 1);
        var vizier = Put(game, Cards.Named("Vizier of Many Faces"), 0, Zone.Graveyard);

        var embalm = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vizier);
        game.Take(embalm, P0);
        Settle(game);

        var token = Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.IsToken);
        var traits = Characteristics.Of(game.State, token);
        Assert.Equal("Runeclaw Bear", token.Card.Name);
        Assert.True(token.Card.NoManaCost);
        Assert.Equal(0, token.Card.ManaCost.ManaValue);
        Assert.Equal([Color.White], traits.Colors.ToArray());
        Assert.Contains("Zombie", traits.Subtypes);
    }

    [Fact]
    public void VizierOfManyFacesCastNormallyKeepsCopiedManaCostAndColor()
    {
        var bear = Bear("Runeclaw Bear", 2, 2);
        var p0 = new ScriptAgent
        {
            Yes = true,
            OnTargets = (s, t) => DecisionResponse.Of(t.Candidates.Where(c => c.IsObject && s.Object(c.Object.Value)?.Card.Name == "Runeclaw Bear").Take(1)),
        };
        var game = Started(p0);
        Flush(game);
        Put(game, bear, 1);
        var vizier = Put(game, Cards.Named("Vizier of Many Faces"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == vizier), P0);
        Settle(game);

        var permanent = game.State.Object(vizier);
        var traits = Characteristics.Of(game.State, permanent);
        Assert.Equal("Runeclaw Bear", permanent.Card.Name);
        Assert.False(permanent.Card.NoManaCost);
        Assert.Equal(2, permanent.Card.ManaCost.ManaValue);
        Assert.Equal([Color.Green], traits.Colors.ToArray());
        Assert.DoesNotContain("Zombie", traits.Subtypes);
    }

    [Fact]
    public void CopyTokenObeysStandingEntryReplacements()
    {
        var game = Started();
        Put(game, Cards.Named("Blind Obedience"), 1);
        var token = game.CreateCopyToken(Bear(), P0);
        Assert.True(game.State.Object(token).Tapped);
    }

    // ---- 4. Taskmaster, Mercenary Mimic: Battlefield/Graveyard target span ----

    [Fact]
    public void TaskmasterCopiesCreatureCardInGraveyardUntilNextTurn()
    {
        var big = Bear("Colossus", 6, 6);
        var p0 = new ScriptAgent
        {
            OnTargets = (s, t) => DecisionResponse.Of(t.Candidates.Where(c => c.IsObject && s.Object(c.Object.Value)?.Card.Name == "Colossus").Take(1)),
        };
        var game = Started(p0);
        var taskmaster = Put(game, Cards.Named("Taskmaster, Mercenary Mimic"), 0);
        Put(game, big, 1, Zone.Graveyard);

        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);

        var traits = Characteristics.Of(game.State, game.State.Object(taskmaster));
        Assert.Equal("Taskmaster, Mercenary Mimic", game.State.Object(taskmaster).Card.Name);
        Assert.Equal(6, traits.Power);
        Assert.Equal(6, traits.Toughness);
        Assert.Contains("Mercenary", traits.Subtypes);
        Assert.Contains("Villain", traits.Subtypes);
    }

    // ---- 5. Bruna, Light of Alabaster: AnyNumber Aura choice ----

    [Fact]
    public void BrunaAttachesAurasFromBattlefieldAndGraveyardOnAttack()
    {
        var p0 = new ScriptAgent
        {
            Yes = true,
            OnTargets = (s, t) => DecisionResponse.Of(t.Candidates.Take(t.Max)),
        };
        var game = Started(p0);
        var bruna = Put(game, Cards.Named("Bruna, Light of Alabaster"), 0);
        var auraInGraveyard = Put(game, Cards.Named("Rancor"), 0, Zone.Graveyard);
        var otherBear = Put(game, Bear(), 1);
        var auraOnField = Put(game, Cards.Named("Holy Strength"), 1, Zone.Hand);
        game.MoveToZone(auraOnField, Zone.Battlefield, P1, attachTo: otherBear);

        p0.AttackAt = [(bruna, TargetRef.Of(P1))];
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [bruna], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bruna, TargetRef.Of(P1))));
        Settle(game);

        Assert.Equal(bruna, game.State.Object(auraOnField).AttachedTo);
        Assert.Equal(Zone.Battlefield, game.State.Object(auraInGraveyard).Zone);
        Assert.Equal(bruna, game.State.Object(auraInGraveyard).AttachedTo);
    }

    // ---- 6. Unpredictable Cyclone: draw causes ----

    [Fact]
    public void UnpredictableCycloneReplacesCyclingNonlandDrawButNotNormalDraw()
    {
        var game = Started(new EagerAgent(yes: true));
        Flush(game);
        Put(game, Cards.Named("Unpredictable Cyclone"), 0);

        // Normal draw is NOT replaced.
        var topLand = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        game.Draw(P0, 1);
        Assert.Equal(Zone.Hand, game.State.Object(topLand).Zone);

        // Cycling a nonland creature card replaces the draw: exiles until a creature card, casts it free, bottoms the rest.
        var foundBear = Put(game, Bear("Found Bear"), 0, Zone.Library);
        var skippedLand = Put(game, Cards.Basic("Mountain"), 0, Zone.Library);

        var cycler = Put(game, Cards.Named("Street Wraith"), 0, Zone.Hand);
        var cycleAction = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == cycler);
        game.Take(cycleAction, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(foundBear).Zone);
        Assert.Equal(Zone.Library, game.State.Object(skippedLand).Zone);
    }

    // ---- 7. CombatantLimitFor: player-only vs global attack limits ----

    [Fact]
    public void CrawlspaceCapsOnlyAttackersAtPlayerNotPlaneswalker()
    {
        var p0 = new ScriptAgent();
        var game = Started(p0, new ScriptAgent());
        var a1 = Put(game, Bear("A1"), 0);
        var a2 = Put(game, Bear("A2"), 0);
        var a3 = Put(game, Bear("A3"), 0);
        var pw = Put(game, Walker(4), 1);
        Put(game, Cards.Named("Crawlspace"), 1);

        // 2 at player + 1 at planeswalker: all 3 legal.
        p0.AttackAt = [(a1, TargetRef.Of(P1)), (a2, TargetRef.Of(P1)), (a3, TargetRef.Of(pw))];
        game.PlayTurn(P0);

        var attacked = Declared(game);
        Assert.Equal(3, attacked.Count);
        Assert.Equal(TargetRef.Of(pw), attacked[a3]);
    }

    [Fact]
    public void CrawlspaceCapsThreeAttackersAtPlayerToTwo()
    {
        var p0 = new ScriptAgent();
        var game = Started(p0, new ScriptAgent());
        var a1 = Put(game, Bear("A1"), 0);
        var a2 = Put(game, Bear("A2"), 0);
        var a3 = Put(game, Bear("A3"), 0);
        Put(game, Cards.Named("Crawlspace"), 1);

        p0.AttackAt = [(a1, TargetRef.Of(P1)), (a2, TargetRef.Of(P1)), (a3, TargetRef.Of(P1))];
        game.PlayTurn(P0);

        Assert.Equal(2, Declared(game).Count);
    }

    [Fact]
    public void SilentArbiterCapsTotalAttackersAcrossPlayerAndPlaneswalkerToOne()
    {
        var p0 = new ScriptAgent();
        var game = Started(p0, new ScriptAgent());
        var a1 = Put(game, Bear("A1"), 0);
        var a2 = Put(game, Bear("A2"), 0);
        var pw = Put(game, Walker(4), 1);
        Put(game, Cards.Named("Silent Arbiter"), 1);

        p0.AttackAt = [(a1, TargetRef.Of(P1)), (a2, TargetRef.Of(pw))];
        game.PlayTurn(P0);

        Assert.Single(Declared(game));
    }

    // ---- 8. Bounty of the Hunt: per-creature cleanup delayed trigger ----

    [Fact]
    public void BountyOfTheHuntRemovesEachCreaturesDistributedCountersAtCleanup()
    {
        var p0 = new ScriptAgent
        {
            OnTargets = (s, t) => DecisionResponse.Of(t.Candidates.Where(c => c.IsObject && s.Object(c.Object.Value)?.Controller == P0).Take(2)),
        };
        var game = Started(p0);
        Flush(game);
        var b1 = Put(game, Bear("B1"), 0);
        var b2 = Put(game, Bear("B2"), 0);
        var bounty = Put(game, Cards.Named("Bounty of the Hunt"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bounty), P0);
        Settle(game);

        Assert.Equal(2, game.State.Object(b1).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(b2).CountersOf("+1/+1"));

        game.Emit(new StepBegan(Step.Cleanup, P0));
        Settle(game);

        Assert.Equal(0, game.State.Object(b1).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(b2).CountersOf("+1/+1"));
    }

    // ---- 9. Oracle en-Vec: chosen creatures through next-turn delayed trigger ----

    [Fact]
    public void OracleEnVecForcesChosenToAttackBarsUnchosenAndDestroysNonAttackingChosen()
    {
        ObjectId chosenBear = default;
        ObjectId unchosenBear = default;
        var p0 = new ScriptAgent
        {
            OnTargets = (_, t) => DecisionResponse.Of(t.Candidates.Where(c => c == TargetRef.Of(P1)).Take(1)),
        };
        var p1 = new ScriptAgent
        {
            OnTargets = (_, t) => DecisionResponse.Of(t.Candidates.Where(c => c == TargetRef.Of(chosenBear)).Take(1)),
        };
        var game = Started(p0, p1);
        var oracle = Put(game, Cards.Named("Oracle en-Vec"), 0);
        chosenBear = Put(game, Bear("Chosen"), 1);
        unchosenBear = Put(game, Bear("Unchosen"), 1);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == oracle), P0);
        Settle(game);

        // Tap chosenBear (with a stun counter so it doesn't untap on P1's turn) and try to attack with unchosenBear.
        game.Tap(chosenBear);
        game.Emit(new CountersChanged(chosenBear, Game.StunCounter, 1));
        p1.AttackAt = [(unchosenBear, TargetRef.Of(P0))];
        game.PlayTurn(P1);

        // Unchosen creature couldn't attack; chosen creature didn't attack and was destroyed at end step.
        Assert.Empty(Declared(game));
        Assert.Equal(Zone.Graveyard, game.State.Object(chosenBear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(unchosenBear).Zone);
    }

    // ---- 10. Murderous Spoils & Rhuk, Hexgold Nabber: AttachedAsItLeft ----

    [Fact]
    public void MurderousSpoilsGainsControlOfEquipmentAttachedToDestroyedCreature()
    {
        var game = Started();
        Flush(game);
        var bear = Put(game, Bear(), 1);
        var sword = Put(game, Cards.Named("Short Sword"), 1);
        game.Emit(new Attached(sword, bear));

        var spoils = Put(game, Cards.Named("Murderous Spoils"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spoils), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(sword).Controller);
    }

    [Fact]
    public void RhukAttachesEquipmentFromDyingEquippedCreatureToSelf()
    {
        var game = Started();
        var rhuk = Put(game, Cards.Named("Rhuk, Hexgold Nabber"), 0);
        var bear = Put(game, Bear(), 0);
        var sword = Put(game, Cards.Named("Short Sword"), 0);
        game.Emit(new Attached(sword, bear));

        game.Destroy(bear);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(rhuk, game.State.Object(sword).AttachedTo);
    }
}
