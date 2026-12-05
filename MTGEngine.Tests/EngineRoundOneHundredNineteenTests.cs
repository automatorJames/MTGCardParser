namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and nineteen: limits on when an ability triggers that nothing enforced. "For the first time
/// each turn", "during your turn" and "during combat" on a trigger were read by no one; "if it's the first combat phase
/// of the turn" and "first upkeep each turn" were not in the IR; what kept those from running away was that a source
/// could add a phase only once a turn, which also stopped the abilities that may add one again.
/// </summary>
public sealed class EngineRoundOneHundredNineteenTests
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

    /// <summary>Attacks with all it may, and activates the ability of the permanent named whenever it is offered; otherwise passes.</summary>
    sealed class AttackingAgent(string activates = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                ChooseAction action when activates is not null && action.Options.FindIndex(x => x is ActivateAbility a && state.Object(a.Source)?.Card.Name == activates) is var index and >= 0
                    => DecisionResponse.Choose(index),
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    /// <summary>A game whose first player attacks with all it has each combat (and activates <paramref name="activates"/>), not yet in a turn.</summary>
    static Game Attacking(string activates = null) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new AttackingAgent(activates), new EagerAgent(), 0);

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    /// <summary>A spell in the first player's hand with a land to pay for it, cast and resolved, with what it triggers.</summary>
    static void Cast(Game game, string name, string basic)
    {
        Put(game, Cards.Basic(basic), 0);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    [Fact]
    public void AureliaGivesOneMoreCombatATurn()
    {
        // "Whenever Aurelia attacks for the first time each turn, untap all creatures you control. After this phase, there is an additional combat phase."
        var game = Attacking();
        Put(game, Cards.Named("Aurelia, the Warleader"), 0);
        game.PlayTurn(P0);
        Assert.Equal(14, game.P1().Life);
    }

    [Fact]
    public void RaiyuuGivesAnotherCombatOnlyInTheFirst()
    {
        // "Whenever a samurai or warrior you control attacks alone, untap it. If it's the first combat phase of the turn, there is an additional combat phase after this phase."
        var game = Attacking();
        Put(game, Cards.Named("Raiyuu, Storm's Edge"), 0);
        game.PlayTurn(P0);
        Assert.Equal(14, game.P1().Life);
    }

    [Fact]
    public void FinestHourGivesAnotherCombatOnlyInTheFirst()
    {
        // "Exalted. Whenever a creature you control attacks alone, if it's the first combat phase of the turn, untap that creature. After this phase, there is an additional combat phase."
        var game = Attacking();
        Put(game, Cards.Named("Finest Hour"), 0);
        Put(game, Bear, 0);
        game.PlayTurn(P0);
        // A 2/2 with exalted, twice: 3, then 4 since the first exalted lasts the turn.
        Assert.Equal(13, game.P1().Life);
    }

    [Fact]
    public void GenjiGloveGivesAnotherCombatOnlyInTheFirst()
    {
        // "Equipped creature has double strike. Whenever equipped creature attacks, if it's the first combat phase of the turn, untap it. After this phase, there is an additional combat phase."
        var game = Attacking();
        var glove = Put(game, Cards.Named("Genji Glove"), 0);
        var bear = Put(game, Bear, 0);
        game.Emit(new Attached(glove, bear));
        game.PlayTurn(P0);
        // A 2/2 with double strike, twice.
        Assert.Equal(12, game.P1().Life);
    }

    [Fact]
    public void AggravatedAssaultActivatedTwiceGivesTwoMoreCombats()
    {
        // "{3}{r}{r}: untap all creatures you control. After this main phase, there is an additional combat phase followed by an additional main phase. Activate only as a sorcery."
        var game = Attacking("Aggravated Assault");
        Put(game, Cards.Named("Aggravated Assault"), 0);
        Put(game, Cards.Named("Serra Angel"), 0);
        for (var i = 0; i < 10; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        game.PlayTurn(P0);
        // The angel has vigilance: three combats, four damage in each.
        Assert.Equal(8, game.P1().Life);
    }

    [Fact]
    public void KiraCountersOnlyTheFirstSpellEachTurn()
    {
        // "Creatures you control have 'whenever this creature becomes the target of a spell or ability for the first time each turn, counter that spell or ability.'"
        var game = Started();
        var kira = Put(game, Cards.Named("Kira, Great Glass-Spinner"), 1);
        Cast(game, "Lightning Bolt", "Mountain");
        Assert.Equal(Zone.Battlefield, game.State.Object(kira).Zone);
        Assert.Equal(20, game.P1().Life);
        Cast(game, "Lightning Bolt", "Mountain");
        Assert.Equal(Zone.Graveyard, game.State.Object(kira).Zone);
    }

    [Fact]
    public void HeartfireHeroGrowsOnlyTheFirstTimeEachTurn()
    {
        // "Valiant — whenever this creature becomes the target of a spell or ability you control for the first time each turn, put a +1/+1 counter on it."
        var game = Started();
        var hero = Put(game, Cards.Named("Heartfire Hero"), 0);
        Cast(game, "Giant Growth", "Forest");
        Cast(game, "Giant Growth", "Forest");
        Assert.Equal(1, game.State.Object(hero).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    public void MongrelPackLeavesDogsOnlyWhenItDiesDuringCombat(bool inCombat, int dogs)
    {
        // "When this creature dies during combat, create four 1/1 green dog creature tokens."
        var game = Started();
        var pack = Put(game, Cards.Named("Mongrel Pack"), 0);
        if (inCombat)
            game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new DamageDealt(pack, TargetRef.Of(pack), 9, false));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(pack).Zone);
        Assert.Equal(dogs, game.BattlefieldOf(0).Count(x => x.IsToken));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void OniCultAnvilMakesAConstructOnlyDuringYourTurn(bool yourTurn, int constructs)
    {
        // "Whenever one or more artifacts you control leave the battlefield during your turn, create a 1/1 colorless construct artifact creature token. This ability triggers only once each turn."
        var game = Started();
        Put(game, Cards.Named("Oni-Cult Anvil"), 0);
        var rod = Put(game, Cards.Named("Rod of Ruin"), 0);
        if (!yourTurn)
            game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.MoveToZone(rod, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(constructs, game.BattlefieldOf(0).Count(x => x.IsToken));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Aurelia, the Warleader", "Raiyuu, Storm's Edge", "Finest Hour", "Genji Glove", "Aggravated Assault", "Kira, Great Glass-Spinner", "Heartfire Hero", "Mongrel Pack", "Oni-Cult Anvil", "Paradox Haze", "Raph & Leo, Sibling Rivals", "Zariel, Archduke of Avernus" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
