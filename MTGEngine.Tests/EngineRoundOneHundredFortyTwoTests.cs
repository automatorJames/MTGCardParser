using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty-two: attack taxes whose amount is counted as they are paid, and ones paid with a
/// land for each attacker; "+X/+0, where X is …" as a standing pump; triggers on counters of any kind being put, on a
/// permanent entering tapped and on one returned to its controller's hand; artifacts put into graveyards this turn; and
/// an exile that lasts until its source leaves.
/// </summary>
public sealed class EngineRoundOneHundredFortyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no, a number and a choice as told; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0, int? number = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
    static Game Started(int pick = 0, int? number = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(true, pick, number), new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    /// <summary>Player 0 attacks with everything and pays whatever is asked; player 1 doesn't block.</summary>
    static Game Fighting() =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), new GreedyAgent(attacks: false, blocks: false), 0);

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static List<ObjectId> Lands(Game game, string basic, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(basic), player)).ToList();

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    [Fact]
    public void SphereOfSafetyTaxesByTheEnchantmentsItsControllerHas()
    {
        // "Creatures can't attack you or planeswalkers you control unless their controller pays {X} for each of those
        // creatures, where X is the number of enchantments you control."
        var game = Fighting();
        Put(game, Cards.Named("Sphere of Safety"), 1);
        Put(game, Cards.Named("Chance Encounter"), 1);
        Lands(game, "Forest", 3);
        Put(game, Bear(), 0);
        Put(game, Bear("Other Bear"), 0);

        game.PlayTurn(P0);

        // Two enchantments: {2} for each attacker, three lands, so one attacks.
        Assert.Single(Assert.Single(game.Log.OfType<AttackersDeclared>()).Attackers);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(2, game.Log.OfType<TappedForMana>().Count());
    }

    [Fact]
    public void CollectiveRestraintTaxesByItsControllersDomain()
    {
        // "Domain — Creatures can't attack you unless their controller pays {X} for each creature they control that's
        // attacking you, where X is the number of basic land types among lands you control."
        var game = Fighting();
        Put(game, Cards.Named("Collective Restraint"), 1);
        Put(game, Cards.Basic("Plains"), 1);
        Put(game, Cards.Basic("Island"), 1);
        Put(game, Cards.Basic("Swamp"), 1);
        Lands(game, "Forest", 4);
        Put(game, Bear(), 0);
        Put(game, Bear("Other Bear"), 0);

        game.PlayTurn(P0);

        // Three basic land types: {3} for each attacker, four lands, so one attacks.
        Assert.Single(Assert.Single(game.Log.OfType<AttackersDeclared>()).Attackers);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void CollectiveRestraintWithNoBasicLandsCostsNothing()
    {
        var game = Fighting();
        Put(game, Cards.Named("Collective Restraint"), 1);
        Put(game, Bear(), 0);
        Put(game, Bear("Other Bear"), 0);

        game.PlayTurn(P0);

        Assert.Equal(2, Assert.Single(game.Log.OfType<AttackersDeclared>()).Attackers.Count);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void FloodedWoodlandsCostsALandForEachGreenAttacker()
    {
        // "Green creatures can't attack unless their controller sacrifices a land of their choice for each green creature they control that's attacking."
        var game = Fighting();
        Put(game, Cards.Named("Flooded Woodlands"), 1);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        Put(game, Bear(), 0);
        Put(game, Bear("Other Bear"), 0);
        var ox = Put(game, Ox, 0);

        game.PlayTurn(P0);

        // One land: one green creature attacks, and the white one freely.
        var declared = Assert.Single(game.Log.OfType<AttackersDeclared>()).Attackers;
        Assert.Equal(2, declared.Count);
        Assert.Contains(ox, declared);
        Assert.Equal(Zone.Graveyard, game.State.Object(forest).Zone);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void RunechantersPikeCountsInstantsAndSorceriesInTheGraveyard()
    {
        // "Equipped creature has first strike and gets +X/+0, where X is the number of instant and sorcery cards in your graveyard."
        var game = Started();
        var pike = Put(game, Cards.Named("Runechanter's Pike"), 0);
        var cub = Put(game, Cub, 0);
        game.Emit(new Attached(pike, cub));
        Assert.True(Traits(game, cub).HasKeyword("FirstStrike"));
        Assert.Equal(1, Traits(game, cub).Power);
        Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        Put(game, Cub, 0, Zone.Graveyard);
        Put(game, Cards.Named("Shock"), 1, Zone.Graveyard);
        Assert.Equal(3, Traits(game, cub).Power);
        Assert.Equal(1, Traits(game, cub).Toughness);
    }

    [Fact]
    public void SardianCliffstomperCountsMountainsOnItsControllersTurn()
    {
        // "As long as it's your turn and you control four or more Mountains, this creature gets +X/+0, where X is the number of Mountains you control."
        var game = Started();
        var stomper = Put(game, Cards.Named("Sardian Cliffstomper"), 0);
        Lands(game, "Mountain", 3);
        Assert.Equal(0, Traits(game, stomper).Power);
        Lands(game, "Mountain", 2);
        Assert.Equal(5, Traits(game, stomper).Power);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.Equal(0, Traits(game, stomper).Power);
    }

    [Fact]
    public void AllWillBeOneDealsDamageForCountersOfAnyKind()
    {
        // "Whenever you put one or more counters on a permanent or player, this enchantment deals that much damage to
        // target opponent, creature an opponent controls, or planeswalker an opponent controls."
        var game = Started();
        Put(game, Cards.Named("All Will Be One"), 0);
        var cub = Put(game, Cub, 0);
        game.Emit(new CountersChanged(cub, "+1/+1", 2));
        Settle(game);
        Assert.Equal(18, Life(game, P1));
        game.Emit(new CountersChanged(cub, "stun", 1));
        Settle(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void MikeyAndLeoDrawOnceATurnForACounter()
    {
        // "Whenever you put a counter on a creature you control, draw a card. This ability triggers only once each turn."
        var game = Started();
        Put(game, Cards.Named("Mikey & Leo, Chaos & Order"), 0);
        var cub = Put(game, Cub, 0);
        var hand = game.State.Player(P0).Hand.Count;
        game.Emit(new CountersChanged(cub, "+1/+1", 1));
        Settle(game);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        game.Emit(new CountersChanged(cub, "+1/+1", 1));
        Settle(game);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void TheGreatGoblinPingsForCountersOnAGoblin()
    {
        // "Whenever you put one or more counters on a Goblin, Orc, or Army you control, The Great Goblin deals 2 damage to target opponent."
        var game = Started();
        var goblin = Put(game, Cards.Named("The Great Goblin"), 0);
        var cub = Put(game, Cub, 0);
        game.Emit(new CountersChanged(cub, "+1/+1", 1));
        Settle(game);
        Assert.Equal(20, Life(game, P1));
        game.Emit(new CountersChanged(goblin, "+1/+1", 3));
        Settle(game);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void AmuletOfVigorUntapsAPermanentThatEntersTapped()
    {
        // "Whenever a permanent you control enters tapped, untap it."
        var game = Started();
        Put(game, Cards.Named("Amulet of Vigor"), 0);
        var mine = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var theirs = Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        game.MoveToZone(mine, Zone.Battlefield, P0, tapped: true);
        game.MoveToZone(theirs, Zone.Battlefield, P1, tapped: true);
        Assert.True(game.State.Object(mine).Tapped);
        Settle(game);
        Assert.False(game.State.Object(mine).Tapped);
        Assert.True(game.State.Object(theirs).Tapped);
    }

    [Fact]
    public void AzoriusAethermageDrawsWhenAPermanentReturnsToItsControllersHand()
    {
        // "Whenever a permanent is returned to your hand, you may pay {1}. If you do, draw a card."
        var game = Started();
        Put(game, Cards.Named("Azorius Aethermage"), 0);
        Lands(game, "Forest", 1);
        var cub = Put(game, Cub, 0);
        var ox = Put(game, Ox, 1);
        var hand = game.State.Player(P0).Hand.Count;
        game.MoveToZone(ox, Zone.Hand, P1);
        Settle(game);
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
        game.MoveToZone(cub, Zone.Hand, P0);
        Settle(game);
        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void StructuralAssaultCountsTheArtifactsItDestroyed()
    {
        // "Destroy all artifacts, then Structural Assault deals damage to each creature equal to the number of artifacts
        // that were put into graveyards from the battlefield this turn."
        var game = Started();
        Lands(game, "Mountain", 5);
        Put(game, Cards.Named("Amulet of Vigor"), 0);
        Put(game, Cards.Named("Runechanter's Pike"), 1);
        var two = Put(game, Cards.Vanilla("Fence", "{W}", 0, 2), 1);
        var three = Put(game, Cards.Vanilla("Wall", "{W}", 0, 3), 1);
        Cast(game, Cards.Named("Structural Assault"));
        Assert.Equal(Zone.Graveyard, game.State.Object(two).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(three).Zone);
    }

    [Fact]
    public void AnzragsRampageExilesACardForEachArtifactDestroyed()
    {
        // "Destroy all artifacts you don't control, then exile the top X cards of your library, where X is the number of
        // artifacts that were put into graveyards from the battlefield this turn."
        var game = Started();
        Lands(game, "Mountain", 5);
        var mine = Put(game, Cards.Named("Amulet of Vigor"), 0);
        Put(game, Cards.Named("Runechanter's Pike"), 1);
        Put(game, Cards.Named("Amulet of Vigor"), 1);
        var library = game.State.Player(P0).Library.Count;
        Cast(game, Cards.Named("Anzrag's Rampage"));
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(library - 2, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void PeterParkersCameraEntersWithThreeFilmCounters()
    {
        // "This artifact enters with three film counters on it."
        var game = Started();
        var camera = Put(game, Cards.Named("Peter Parker's Camera"), 0);
        Assert.Equal(3, game.State.Object(camera).CountersOf("film"));
    }

    [Fact]
    public void SheriffOfSafePassageEntersWithACounterAndOneForEachOtherCreature()
    {
        // "This creature enters with a +1/+1 counter on it plus an additional +1/+1 counter on it for each other creature you control."
        var game = Started();
        Put(game, Cub, 0);
        Put(game, Cub, 0);
        Put(game, Ox, 1);
        var sheriff = Put(game, Cards.Named("Sheriff of Safe Passage"), 0);
        Settle(game);
        Assert.Equal(3, game.State.Object(sheriff).CountersOf("+1/+1"));
        Assert.Equal(Zone.Battlefield, game.State.Object(sheriff).Zone);
    }

    [Fact]
    public void RhizomeLurcherEntersWithACounterForEachCreatureCardInTheGraveyard()
    {
        // "Undergrowth — This creature enters with a number of +1/+1 counters on it equal to the number of creature cards in your graveyard."
        var game = Started();
        Put(game, Cub, 0, Zone.Graveyard);
        Put(game, Ox, 0, Zone.Graveyard);
        Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Put(game, Cub, 1, Zone.Graveyard);
        var lurcher = Put(game, Cards.Named("Rhizome Lurcher"), 0);
        Assert.Equal(2, game.State.Object(lurcher).CountersOf("+1/+1"));
    }

    [Fact]
    public void HixusExilesTheCreatureThatHitItsControllerUntilItLeaves()
    {
        // "Whenever a creature deals combat damage to you, if Hixus entered this turn, exile that creature until Hixus leaves the battlefield."
        var game = Started();
        var hixus = Put(game, Cards.Named("Hixus, Prison Warden"), 1);
        var cub = Put(game, Cub, 0);
        game.DealDamage(cub, TargetRef.Of(P1), 1, combat: true);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(cub).Zone);
        game.MoveToZone(hixus, Zone.Graveyard, P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(cub).Zone);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "All Will Be One", "Amulet of Vigor", "Anzrag's Rampage", "Azorius Aethermage", "Collective Restraint", "Flooded Woodlands", "Hixus, Prison Warden",
                     "Katilda, Dawnhart Martyr // Katilda's Rising Dawn", "Mikey & Leo, Chaos & Order", "Peter Parker's Camera", "Reclamation", "Rhizome Lurcher", "Runechanter's Pike",
                     "Sardian Cliffstomper", "Sheriff of Safe Passage", "Sphere of Safety", "Structural Assault", "The Great Goblin",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
