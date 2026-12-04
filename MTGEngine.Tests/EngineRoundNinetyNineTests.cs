using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// The ninety-ninth engine round: replacements that stand on the battlefield (life gained, counters put, tokens
/// created, a permanent's own entry price), the top card of a library revealed, crewing as though stronger, and
/// "must be blocked if able" as a permanent's own rule.
/// </summary>
public sealed class EngineRoundNinetyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), first ?? new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    sealed class AttackOnlyAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAction => DecisionResponse.Pass,
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void LifeGainedIsDoubledAndRaised()
    {
        // Boon Reflection: "if you would gain life, you gain twice that much life instead."
        var game = Started();
        Put(game, Cards.Named("Boon Reflection"), 0);
        game.ChangeLife(P0, 3, "gain");
        Assert.Equal(26, game.P0().Life);
        // Only its controller's.
        game.ChangeLife(P1, 3, "gain");
        Assert.Equal(23, game.P1().Life);
        // Losing life isn't gaining it.
        game.ChangeLife(P0, -2, "lose");
        Assert.Equal(24, game.P0().Life);

        // Angel of Vitality: "if you would gain life, you gain that much life plus 1 instead" — added before it's doubled.
        Put(game, Cards.Named("Angel of Vitality"), 0);
        game.ChangeLife(P0, 3, "gain");
        Assert.Equal(24 + (3 + 1) * 2, game.P0().Life);
    }

    [Fact]
    public void LifeGainedBecomesLifeLostOrNothing()
    {
        // Tainted Remedy: "if an opponent would gain life, that player loses that much life instead."
        var game = Started();
        Put(game, Cards.Named("Tainted Remedy"), 0);
        game.ChangeLife(P1, 3, "gain");
        Assert.Equal(17, game.P1().Life);
        game.ChangeLife(P0, 3, "gain");
        Assert.Equal(23, game.P0().Life);

        // Sulfuric Vortex: "if a player would gain life, that player gains no life instead."
        var still = Started();
        Put(still, Cards.Named("Sulfuric Vortex"), 0);
        still.ChangeLife(P0, 3, "gain");
        still.ChangeLife(P1, 3, "gain");
        Assert.Equal(20, still.P0().Life);
        Assert.Equal(20, still.P1().Life);
    }

    [Fact]
    public void CountersPutAreAddedToAndDoubled()
    {
        // Hardened Scales: "if one or more +1/+1 counters would be put on a creature you control, that many plus one +1/+1 counters are put on it instead."
        var game = Started();
        Put(game, Cards.Named("Hardened Scales"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var theirs = Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        game.Emit(new CountersChanged(theirs, "+1/+1", 1));
        game.Emit(new CountersChanged(bear, "charge", 1));
        Assert.Equal(2, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(theirs).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(bear).CountersOf("charge"));

        // Corpsejack Menace: "twice that many +1/+1 counters are put on it instead" — after the one more.
        Put(game, Cards.Named("Corpsejack Menace"), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Assert.Equal(2 + (1 + 1) * 2, game.State.Object(bear).CountersOf("+1/+1"));
        // Taking counters off isn't putting them on.
        game.Emit(new CountersChanged(bear, "+1/+1", -1));
        Assert.Equal(5, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void CountersPutAreReducedAndPlayersCountersRaised()
    {
        // Vizier of Remedies: "if one or more -1/-1 counters would be put on a creature you control, that many -1/-1 counters minus one are put on it instead."
        var game = Started();
        Put(game, Cards.Named("Vizier of Remedies"), 0);
        var giant = Put(game, Cards.Vanilla("Giant", "{3}{G}", 5, 5), 0);
        game.Emit(new CountersChanged(giant, "-1/-1", 2));
        Assert.Equal(1, game.State.Object(giant).CountersOf("-1/-1"));
        var events = game.Log.Count;
        game.Emit(new CountersChanged(giant, "-1/-1", 1));
        Assert.Equal(1, game.State.Object(giant).CountersOf("-1/-1"));
        Assert.Equal(events, game.Log.Count);

        // Winding Constrictor: one more of each kind on an artifact or creature you control, and of the counters you get.
        var snake = Started();
        Put(snake, Cards.Named("Winding Constrictor"), 0);
        var bear = Put(snake, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        snake.Emit(new CountersChanged(bear, "shield", 1));
        snake.Emit(new PoisonChanged(P0, 1));
        snake.Emit(new PoisonChanged(P1, 1));
        snake.Emit(new EnergyChanged(P0, 2));
        Assert.Equal(2, snake.State.Object(bear).CountersOf("shield"));
        Assert.Equal(2, snake.P0().Poison);
        Assert.Equal(1, snake.P1().Poison);
        Assert.Equal(3, snake.P0().Energy);
    }

    [Fact]
    public void TokensCreatedAreDoubledAndTripled()
    {
        // Anointed Procession: "if an effect would create one or more tokens under your control, it creates twice that many of those tokens instead."
        var game = Started();
        Put(game, Cards.Named("Anointed Procession"), 0);
        var alarm = Cards.Named("Raise the Alarm").Abilities.OfType<SpellAbility>().Single().Effect;
        var after = Interpreter.Execute(alarm, new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.Card.IsToken && x.Card.Subtypes.Contains("Soldier")));
        // The further tokens are among what the effect created.
        Assert.Equal(4, after.Affected.Count);
        // The opponent's tokens aren't doubled.
        Interpreter.Execute(alarm, new EffectContext(game, P1, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(2, game.BattlefieldOf(1).Count(x => x.Card.IsToken));

        // Ojer Taq: "if one or more creature tokens would be created under your control, three times that many of those tokens are created instead."
        var taq = Started();
        Put(taq, Cards.Named("Ojer Taq, Deepest Foundation // Temple of Civilization"), 0);
        taq.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Soldier"], Colors: ["White"], Power: new Fixed(1), Toughness: new Fixed(1)), P0);
        Assert.Equal(3, taq.BattlefieldOf(0).Count(x => x.Card.IsToken));
        Assert.Equal(2, taq.ExtraTokens.Count);
        // A treasure isn't a creature token.
        taq.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        Assert.Equal(4, taq.BattlefieldOf(0).Count(x => x.Card.IsToken));
        Assert.Empty(taq.ExtraTokens);
    }

    [Fact]
    public void MoxDiamondEntersOnlyForALandDiscarded()
    {
        // "If this artifact would enter, you may discard a land card instead. If you do, put this artifact onto the battlefield. If you don't, put it into its owner's graveyard."
        var game = Started();
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var mox = Put(game, Cards.Named("Mox Diamond"), 0);
        Assert.Equal(Zone.Battlefield, game.State.Object(mox).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(forest).Zone);

        // With no land card to discard it goes to the graveyard.
        var second = Put(game, Cards.Named("Mox Diamond"), 0);
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
    }

    [Fact]
    public void LotusValeEntersOnlyForTwoUntappedLandsSacrificed()
    {
        // "If this land would enter, sacrifice two untapped lands instead. If you do, put this land onto the battlefield. If you don't, put it into its owner's graveyard."
        var game = Started();
        var only = Put(game, Cards.Basic("Forest"), 0);
        var early = Put(game, Cards.Named("Lotus Vale"), 0);
        // One land isn't two: nothing is sacrificed and the vale is put into the graveyard.
        Assert.Equal(Zone.Graveyard, game.State.Object(early).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(only).Zone);

        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var vale = Put(game, Cards.Named("Lotus Vale"), 0);
        Assert.Equal(Zone.Battlefield, game.State.Object(vale).Zone);
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.Card.Name == "Forest"));
    }

    [Fact]
    public void HotshotMechanicCrewsAsThoughItsPowerWereTwoGreater()
    {
        // Irontread Crusher has crew 3; a 2/1 alone can't crew it, a Hotshot Mechanic (2/1, "crews vehicles as though its power were 2 greater") can.
        var plain = Started();
        var crusher = Put(plain, Cards.Named("Irontread Crusher"), 0);
        Put(plain, Cards.Vanilla("Scout", "{1}{W}", 2, 1), 0);
        Assert.DoesNotContain(plain.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == crusher);

        var game = Started();
        var vehicle = Put(game, Cards.Named("Irontread Crusher"), 0);
        var mechanic = Put(game, Cards.Named("Hotshot Mechanic"), 0);
        var crew = Assert.Single(game.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == vehicle);
        game.Take(crew, P0);
        game.ResolveStack();
        Assert.True(game.State.Object(mechanic).Tapped);
        Assert.True(Characteristics.Of(game.State, game.State.Object(vehicle)).IsCreature);
    }

    [Fact]
    public void GoblinFireFiendMustBeBlockedIfAble()
    {
        // "This creature must be blocked if able": the defender, who would block nothing, blocks it with one creature.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new AttackOnlyAgent(), new PassiveAgent(), 0);
        var fiend = Put(game, Cards.Named("Goblin Fire Fiend"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var wall = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), 1);
        Put(game, Cards.Vanilla("Other Wall", "{1}{W}", 0, 4), 1);

        game.PlayTurn(P0);

        var blocks = Assert.Single(game.Log.OfType<BlockersDeclared>()).Blocks;
        Assert.Equal((wall, fiend), Assert.Single(blocks));
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Fact]
    public void CourserOfKruphixShowsTheTopCardOfItsControllersLibrary()
    {
        // "Play with the top card of your library revealed": every player knows it, and the next one once it's gone.
        var game = Started();
        var top = game.P0().Library[0];
        Assert.False(game.State.Object(top).IsKnownTo(P1));
        Put(game, Cards.Named("Courser of Kruphix"), 0);
        game.CheckStateAndTriggers();
        Assert.True(game.State.Object(top).IsKnownTo(P1));
        Assert.False(game.State.Object(game.P1().Library[0]).IsKnownTo(P0));
        Assert.False(game.State.Object(game.P0().Library[1]).IsKnownTo(P1));

        game.Draw(P0, 1);
        game.CheckStateAndTriggers();
        Assert.True(game.State.Object(game.P0().Library[0]).IsKnownTo(P1));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Boon Reflection", "Angel of Vitality", "Tainted Remedy", "Sulfuric Vortex", "Lich", "Hardened Scales", "Corpsejack Menace", "Vizier of Remedies", "Winding Constrictor", "Anointed Procession", "Mox Diamond", "Lotus Vale", "Hotshot Mechanic", "Goblin Fire Fiend", "Courser of Kruphix" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
