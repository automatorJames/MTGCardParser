using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy-seven: override batch 172 — keyword costs and keyword actions. A keyword given
/// with "its cost is equal to its mana cost" (scavenge, embalm, mayhem, replicate, madness, foretell) costs the card's own
/// mana cost as it's paid, and a card with no mana cost can't pay it; "you may pay {0} rather than pay the echo cost" is
/// offered beside echo, and "… rather than pay cycling costs" leaves a cycling ability its discard; mobilize and
/// firebending with an x; toxic gained as a keyword. Found on the way: flashback given to a card with no mana cost cast it
/// for nothing, and transmute and reinforce were cycling.
/// </summary>
public sealed class EngineRoundTwoHundredSeventySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// Takes the targets it prefers first (then the other player's, then its own), answers yes or no as <see cref="Answer"/>
    /// says for the prompt, the largest number, the first option; passes priority. Remembers what it was asked.
    /// </summary>
    sealed class Agent(bool yes = true) : IDecisionMaker
    {
        public Func<string, bool> Answer { get; set; } = _ => yes;
        public HashSet<TargetRef> Prefer { get; } = [];
        /// <summary>When set, <see cref="Prefer"/> holds only for choices whose prompt says this.</summary>
        public string PreferFor { get; set; }
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => Prefer.Contains(x) && (PreferFor is null || targets.Prompt.Contains(PreferFor, StringComparison.OrdinalIgnoreCase)) ? -1 : x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(Math.Max(targets.Min, 1))),
                YesNo asked => new DecisionResponse(Yes: Answer(asked.Prompt)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }

        public bool WasAsked(string text) => Asked.OfType<YesNo>().Any(x => x.Prompt.Contains(text, StringComparison.OrdinalIgnoreCase));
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

    static (Game Game, Agent Me, Agent Them) Started(bool yes = true)
    {
        var me = new Agent(yes);
        var them = new Agent(false);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, them, 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.CheckStateAndTriggers();
        return (game, me, them);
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

    static int Pool(Game game, int player = 0) => game.State.Player(new PlayerId(player)).Pool.Total;

    static int Hand(Game game, int player = 0) => game.State.Player(new PlayerId(player)).Hand.Count;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Bear(string name = "Bear", string cost = "{1}{G}", int size = 2) => Cards.Vanilla(name, cost, size, size);

    static IEnumerable<ActivateAbility> Activations(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source);

    static IEnumerable<CastSpell> Casts(Game game, ObjectId card, int alternative) => game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card && x.Alternative == alternative);

    static void Activate(Game game, ObjectId source) => game.Take(Activations(game, source).First(), P0);

    /// <summary>The cards in P0's hand made exactly <paramref name="count"/>, with <paramref name="keep"/> among them.</summary>
    static void HandOf(Game game, int count, ObjectId keep)
    {
        while (Hand(game) < count)
            Put(game, Cards.Basic("Island"), 0, Zone.Hand);
        foreach (var extra in game.State.Player(P0).Hand.Where(x => x != keep).Take(Math.Max(0, Hand(game) - count)).ToList())
            game.MoveToZone(extra, Zone.Library, P0);
    }

    // ---- Keywords given with the card's mana cost as their cost ----

    [Fact]
    public void VarolzGivesScavengeForTheCardsOwnManaCostAndNoneToACardWithoutOne()
    {
        // "Each creature card in your graveyard has scavenge. The scavenge cost is equal to its mana cost."
        var (game, _, _) = Started();
        var varolz = Put(game, Cards.Named("Varolz, the Scar-Striped"), 0);
        var big = Put(game, Bear("Big", "{3}{G}{G}", 5), 0, Zone.Graveyard);
        var arbor = Put(game, Cards.Named("Dryad Arbor"), 0, Zone.Graveyard);
        Assert.Empty(Activations(game, big));

        Flush(game);
        // Dryad Arbor has no mana cost, so its scavenge cost can't be paid (rule 118.6).
        Assert.Empty(Activations(game, arbor));
        var before = Pool(game);
        Activate(game, big);
        Settle(game);

        Assert.Equal(before - 5, Pool(game));
        Assert.Equal(Zone.Exile, Where(game, big));
        Assert.Equal(5, game.State.Object(varolz).CountersOf("+1/+1"));
    }

    [Fact]
    public void VarolzsScavengeIsOnlyForCreatureCardsInYourOwnGraveyard()
    {
        var (game, _, _) = Started();
        Put(game, Cards.Named("Varolz, the Scar-Striped"), 0);
        var theirs = Put(game, Bear(), 1, Zone.Graveyard);
        var spell = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Flush(game);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == theirs || x.Source == spell);
    }

    [Fact]
    public void CurseclothWrappingsGivesEmbalmUntilEndOfTurnForTheCardsManaCost()
    {
        // "{t}: target creature card in your graveyard gains embalm until end of turn. The embalm cost is equal to its mana cost."
        var (game, _, _) = Started();
        var cloth = Put(game, Cards.Named("Cursecloth Wrappings"), 0);
        var bear = Put(game, Bear("Bear", "{2}{G}", 2), 0, Zone.Graveyard);
        Flush(game);
        Assert.Empty(Activations(game, bear));

        Activate(game, cloth);
        Settle(game);
        var before = Pool(game);
        Activate(game, bear);
        Settle(game);

        Assert.Equal(before - 3, Pool(game));
        Assert.Equal(Zone.Exile, Where(game, bear));
        var token = Assert.Single(game.State.Battlefield, x => x.IsToken);
        var traits = Characteristics.Of(game.State, token);
        Assert.Contains("Zombie", traits.Subtypes);
        Assert.Contains(Color.White, traits.Colors);
        // A zombie, so "zombies you control get +1/+1".
        Assert.Equal(3, traits.Power);
    }

    [Fact]
    public void GreenGoblinGivesMayhemForTheManaCostToCardsDiscardedThisTurn()
    {
        // "Goblin formula — each nonland card in your graveyard has mayhem. The mayhem cost is equal to its mana cost."
        var (game, _, _) = Started();
        var norman = Put(game, Cards.Named("Norman Osborn // Green Goblin"), 0);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        game.Discard(P0, shock);
        var older = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Flush(game);
        // Norman Osborn's own face gives nothing.
        Assert.Empty(Casts(game, shock, Game.MayhemCast));

        game.Transform(norman);
        Assert.Single(Casts(game, shock, Game.MayhemCast));
        // Mayhem casts only a card discarded this turn.
        Assert.Empty(Casts(game, older, Game.MayhemCast));

        var before = Pool(game);
        game.Take(Casts(game, shock, Game.MayhemCast).First(), P0);
        Settle(game);
        Assert.Equal(before - 1, Pool(game));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void DjinnIlluminatusGivesInstantsAndSorceriesReplicateForTheirManaCost()
    {
        // "Each instant and sorcery spell you cast has replicate. The replicate cost is equal to its mana cost."
        var (game, me, _) = Started();
        Put(game, Cards.Named("Djinn Illuminatus"), 0);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 6));
        var hand = Hand(game);

        game.Take(Casts(game, divination, -1).First(), P0);
        Settle(game);

        // {2}{u} for the spell and {2}{u} once more for a copy: two draws of two.
        Assert.True(me.WasAsked("replicate"));
        Assert.Equal(0, Pool(game));
        Assert.Equal(hand - 1 + 4, Hand(game));
    }

    [Fact]
    public void DjinnIlluminatusGivesNoReplicateToACreatureSpellOrToAnOpponentsSpells()
    {
        var (game, me, them) = Started();
        Put(game, Cards.Named("Djinn Illuminatus"), 1);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        Flush(game);

        game.Take(Casts(game, divination, -1).First(), P0);
        Settle(game);
        game.Take(Casts(game, bear, -1).First(), P0);
        Settle(game);

        Assert.False(me.WasAsked("replicate"));
    }

    [Fact]
    public void FalkenrathGorgerGivesVampireCardsYouOwnMadnessForTheirManaCost()
    {
        // "Each vampire creature card you own that isn't on the battlefield has madness. The madness cost is equal to its mana cost."
        var (game, me, them) = Started();
        them.Answer = _ => true;
        Put(game, Cards.Named("Falkenrath Gorger"), 0);
        var vampire = Put(game, Cards.Named("Vampire Interloper"), 0, Zone.Hand);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var theirs = Put(game, Cards.Named("Vampire Interloper"), 1, Zone.Hand);
        Flush(game);
        Flush(game, 1);
        var before = Pool(game);

        game.Discard(P0, vampire);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, vampire));
        Assert.Equal(before - 2, Pool(game));

        // Not a vampire; not a card P0 owns.
        game.Discard(P0, bear);
        game.Discard(P1, theirs);
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, theirs));
    }

    [Fact]
    public void DreamDevourerForetellsForTheManaCostLessTwoAndTheCostStaysWithTheCard()
    {
        // "Each nonland card in your hand without foretell has foretell. Its foretell cost is equal to its mana cost reduced by {2}."
        // "Whenever you foretell a card, this creature gets +2/+0 until end of turn."
        var (game, _, _) = Started();
        var devourer = Put(game, Cards.Named("Dream Devourer"), 0);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        var island = Put(game, Cards.Basic("Island"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        Assert.Empty(Casts(game, island, Game.ForetellExile));

        game.Take(Casts(game, divination, Game.ForetellExile).First(), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, divination));
        Assert.True(game.State.Object(divination).FaceDown);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(devourer)).Power);
        // Not on the turn it was foretold.
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        Assert.Empty(Casts(game, divination, -7));

        // Dream Devourer gone, the next turn: {2}{u} less {2} is {u}.
        game.MoveToZone(devourer, Zone.Graveyard);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        var hand = Hand(game);
        game.Take(Casts(game, divination, -7).First(), P0);
        Settle(game);
        Assert.Equal(hand + 2, Hand(game));
        Assert.Equal(Zone.Graveyard, Where(game, divination));
    }

    [Fact]
    public void FlashbackGivenToACardWithNoManaCostCantBePaid()
    {
        // Snapcaster Mage gives flashback for the card's mana cost; Ancestral Vision has none, so it can't be cast that way
        // (rule 118.6). It was cast for nothing.
        var (game, me, _) = Started();
        var vision = Put(game, Cards.Named("Ancestral Vision"), 0, Zone.Graveyard);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Flush(game);

        me.Prefer.Add(TargetRef.Of(vision));
        Put(game, Cards.Named("Snapcaster Mage"), 0);
        Settle(game);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == vision);

        me.Prefer.Clear();
        me.Prefer.Add(TargetRef.Of(shock));
        Put(game, Cards.Named("Snapcaster Mage"), 0);
        Settle(game);
        Assert.Single(Casts(game, shock, -2));
    }

    [Fact]
    public void NinjaTeenCastsCreatureCardsFromYourGraveyardForTheSneakItGivesThem()
    {
        // Level 3: "Creature cards in your graveyard have sneak {3}{b}." "You may cast creature spells from your graveyard
        // using their sneak abilities."
        var (game, _, _) = Started();
        var teen = Put(game, Cards.Named("Ninja Teen"), 0);
        var attacker = Put(game, Bear("Attacker"), 0);
        var big = Put(game, Bear("Big", "{5}{G}{G}", 7), 0, Zone.Graveyard);
        var spell = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        game.Emit(new AttackersDeclared(P0, [attacker]));
        game.Emit(new BlockersDeclared(P1, []));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Flush(game);
        // Level 1: nothing from the graveyard.
        Assert.Empty(Casts(game, big, -18));

        game.Emit(new CountersChanged(teen, "class-level", 2));
        Assert.Empty(Casts(game, spell, -18));
        var before = Pool(game);
        game.Take(Casts(game, big, -18).First(), P0);
        Settle(game);

        Assert.Equal(before - 4, Pool(game));
        Assert.Equal(Zone.Battlefield, Where(game, big));
        Assert.Equal(Zone.Hand, Where(game, attacker));
    }

    // ---- Paying something else rather than a keyword's cost ----

    [Fact]
    public void ThickSkinnedGoblinOffersZeroRatherThanTheEchoCost()
    {
        // "You may pay {0} rather than pay the echo cost for permanents you control."
        var (game, me, _) = Started();
        me.Answer = prompt => prompt.Contains("rather than", StringComparison.OrdinalIgnoreCase);
        Put(game, Cards.Named("Thick-Skinned Goblin"), 0);
        var marshal = Put(game, Cards.Named("Mogg War Marshal"), 0);
        Settle(game);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.True(me.WasAsked("rather than the echo cost"));
        Assert.Equal(Zone.Battlefield, Where(game, marshal));
        // Paid: no echo the next upkeep.
        me.Asked.Clear();
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.False(me.WasAsked("echo"));
        Assert.Equal(Zone.Battlefield, Where(game, marshal));
    }

    [Fact]
    public void TheZeroForEchoIsAChoiceAndOnlyForPermanentsYouControl()
    {
        var (game, me, _) = Started(yes: false);
        Put(game, Cards.Named("Thick-Skinned Goblin"), 0);
        var declined = Put(game, Cards.Named("Mogg War Marshal"), 0);
        Put(game, Cards.Named("Thick-Skinned Goblin"), 1);
        Settle(game);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        // Declined, and no mana for the echo cost itself.
        Assert.True(me.WasAsked("rather than the echo cost"));
        Assert.Equal(Zone.Graveyard, Where(game, declined));

        // The opponent's goblin offers P0 nothing.
        var (other, asked, _) = Started();
        Put(other, Cards.Named("Thick-Skinned Goblin"), 1);
        var marshal = Put(other, Cards.Named("Mogg War Marshal"), 0);
        Settle(other);
        other.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(other);
        Assert.False(asked.WasAsked("rather than"));
        Assert.Equal(Zone.Graveyard, Where(other, marshal));
    }

    [Fact]
    public void NewPerspectivesMakesCyclingFreeWithSevenOrMoreCardsInHand()
    {
        // "As long as you have seven or more cards in hand, you may pay {0} rather than pay cycling costs."
        var (game, _, _) = Started();
        Put(game, Cards.Named("New Perspectives"), 0);
        Settle(game);
        var wraith = Put(game, Cards.Named("Street Wraith"), 0, Zone.Hand);
        HandOf(game, 7, wraith);
        var life = Life(game, P0);

        Activate(game, wraith);
        Settle(game);
        Assert.Equal(life, Life(game, P0));
        Assert.Equal(Zone.Graveyard, Where(game, wraith));

        // Six cards: the cycling cost (pay 2 life) is paid.
        var second = Put(game, Cards.Named("Street Wraith"), 0, Zone.Hand);
        HandOf(game, 6, second);
        Activate(game, second);
        Settle(game);
        Assert.Equal(life - 2, Life(game, P0));
    }

    [Fact]
    public void TransmuteIsNotCycling()
    {
        // Transmute and reinforce discard the card too, but they aren't cycling: Lightning Rift doesn't see them, "players can't
        // cycle" doesn't stop them, and New Perspectives doesn't pay for them. Transmute was marked as cycling.
        var (game, _, _) = Started();
        Put(game, Cards.Named("Lightning Rift"), 0);
        Put(game, Cards.Named("New Perspectives"), 0);
        Settle(game);
        var guard = Put(game, Cards.Named("Dimir House Guard"), 0, Zone.Hand);
        HandOf(game, 8, guard);
        Flush(game);
        var before = Pool(game);

        Activate(game, guard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, guard));
        Assert.Equal(before - 3, Pool(game));
        Assert.Equal(20, Life(game, P1));

        // Cycling is seen: Lightning Rift deals 2 damage for {1}.
        var wraith = Put(game, Cards.Named("Street Wraith"), 0, Zone.Hand);
        Activate(game, wraith);
        Settle(game);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void AgentMariaHillTriggersWhenTheCasterTapsHerForTeamwork()
    {
        // "Whenever Agent Maria Hill becomes tapped to pay a teamwork cost, put a +1/+1 counter on her and draw a card." The
        // caster chooses what to tap for teamwork.
        foreach (var tapsHer in new[] { true, false })
        {
            var (game, me, _) = Started();
            var maria = Put(game, Cards.Named("Agent Maria Hill"), 0);
            var big = Put(game, Bear("Big", "{2}{G}", 3), 0);
            Put(game, Bear("Theirs"), 1);
            me.Prefer.Add(TargetRef.Of(tapsHer ? maria : big));
            me.PreferFor = "teamwork";
            var blast = Put(game, Cards.Named("Repulsor Blast"), 0, Zone.Hand);
            Flush(game);
            var hand = Hand(game);

            game.Take(Casts(game, blast, -1).First(), P0);
            Settle(game);

            Assert.Contains(game.Log, x => x is CastOptionsChosen { Options: var options } && options.Contains("Teamwork"));
            Assert.Equal(tapsHer, game.State.Object(maria).Tapped);
            Assert.NotEqual(tapsHer, game.State.Object(big).Tapped);
            Assert.Equal(tapsHer ? 1 : 0, game.State.Object(maria).CountersOf("+1/+1"));
            Assert.Equal(hand - 1 + (tapsHer ? 1 : 0), Hand(game));
        }
    }

    // ---- Keyword actions with an x, and toxic gained ----

    [Fact]
    public void AvengerOfTheFallenMobilizesForTheCreatureCardsInTheGraveyardAsTheTriggerResolves()
    {
        // "Mobilize x, where x is the number of creature cards in your graveyard."
        var (game, _, _) = Started();
        var avenger = Put(game, Cards.Named("Avenger of the Fallen"), 0);
        Put(game, Bear("One"), 0, Zone.Graveyard);
        Put(game, Bear("Two"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Put(game, Bear("Theirs"), 1, Zone.Graveyard);

        game.Emit(new AttackersDeclared(P0, [avenger]));
        game.CheckStateAndTriggers();
        // A third arrives before the trigger resolves.
        Put(game, Bear("Three"), 0, Zone.Graveyard);
        game.ResolveStack();
        game.CheckStateAndTriggers();

        var tokens = game.State.Battlefield.Where(x => x.IsToken && x.Controller == P0).ToList();
        Assert.Equal(3, tokens.Count);
        Assert.All(tokens, x => Assert.True(x.Tapped));
    }

    [Fact]
    public void FireLordZukoFirebendsForItsPowerAndCountsWhatComesFromExile()
    {
        // "Firebending x, where x is Fire Lord Zuko's power." "Whenever you cast a spell from exile and whenever a permanent
        // you control enters from exile, put a +1/+1 counter on each creature you control."
        var (game, _, _) = Started();
        var zuko = Put(game, Cards.Named("Fire Lord Zuko"), 0);
        var bear = Put(game, Bear(), 0);

        game.MoveToZone(bear, Zone.Exile);
        game.MoveToZone(bear, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(zuko).CountersOf("+1/+1"));

        // An opponent's permanent, and one from a graveyard: nothing.
        var theirs = Put(game, Bear("Theirs"), 1, Zone.Exile);
        game.MoveToZone(theirs, Zone.Battlefield, P1);
        var returned = Put(game, Bear("Returned"), 0, Zone.Graveyard);
        game.MoveToZone(returned, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(zuko).CountersOf("+1/+1"));

        // A spell cast from exile (a card plotted on an earlier turn).
        var plotted = Put(game, Cards.Named("Divination"), 0, Zone.Exile);
        game.Emit(new ChoiceRecorded(plotted, "PlottedTurn", "0"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == plotted), P0);
        Settle(game);
        Assert.Equal(2, game.State.Object(zuko).CountersOf("+1/+1"));

        // Power 4 now: four red as it attacks.
        game.Emit(new AttackersDeclared(P0, [zuko]));
        Settle(game);
        Assert.Equal(4, game.State.Player(P0).Pool.Colored.GetValueOrDefault(Color.Red));
    }

    [Fact]
    public void MonumentToPerfectionNeedsNineDifferentlyNamedLandsAndGainsToxicNine()
    {
        // "{3}: this artifact becomes a 9/9 Phyrexian Construct artifact creature, loses all abilities, and gains indestructible
        // and toxic 9. Activate only if there are nine or more lands with different names among the basic, Sphere, and Locus
        // lands you control."
        var (game, _, _) = Started();
        var monument = Put(game, Cards.Named("Monument to Perfection"), 0);
        string[] names = ["Plains", "Island", "Swamp", "Mountain", "Forest", "Wastes", "Snow-Covered Plains", "Snow-Covered Island"];
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
        Put(game, Cards.Basic("Plains"), 0);
        Flush(game);
        // Nine basics, eight names; only the search.
        Assert.Single(Activations(game, monument));

        Put(game, Cards.Basic("Snow-Covered Swamp"), 0);
        Assert.Equal(2, Activations(game, monument).Count());
        game.Take(Activations(game, monument).OrderBy(x => x.Index).Last(), P0);
        Settle(game);

        var traits = Characteristics.Of(game.State, game.State.Object(monument));
        Assert.True(traits.IsCreature);
        Assert.Equal(9, traits.Power);
        Assert.True(traits.HasKeyword("Indestructible"));
        Assert.Contains("Toxic:9", traits.Keywords);
        Assert.Empty(traits.Abilities.OfType<ActivatedAbility>());
    }
}
