using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and eighty-three: override batch 86 — a shield that depends on what it protects, white mana on X, and
/// lists of keyword counters — and keyword counters named run together.
/// </summary>
public sealed class EngineRoundOneHundredEightyThreeTests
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    [Theory]
    [InlineData("Grizzly Bears", 1)]
    [InlineData("Hill Giant", 2)]
    public void ElvishHealerPreventsTwoForAGreenCreatureAndOneOtherwise(string name, int dealt)
    {
        var game = Started();
        var healer = Put(game, Cards.Named("Elvish Healer"), 0);
        var creature = Put(game, Cards.Named(name), 1);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == healer), P0);
        Settle(game);
        game.DealDamage(null, TargetRef.Of(creature), 3, combat: false);

        Assert.Equal(dealt, game.State.Object(creature).Damage);
    }

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword(keyword);

    [Fact]
    public void AtalyasXIsPaidOnlyWithWhiteMana()
    {
        // Three red and one white: X can be at most 1, so 1 of the 3 damage is prevented.
        var game = Started();
        var atalya = Put(game, Cards.Named("Atalya, Samite Master"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 1);
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        game.Emit(new ManaAdded(P0, Color.White, 1));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == atalya), P0);
        Settle(game);
        game.DealDamage(null, TargetRef.Of(giant), 3, combat: false);

        Assert.Equal(2, game.State.Object(giant).Damage);
    }

    [Fact]
    public void QarsiRevenantRenewsWithFlyingDeathtouchAndLifelinkCountersOnTheTarget()
    {
        var game = Started();
        var revenant = Put(game, Cards.Named("Qarsi Revenant"), 0, Zone.Graveyard);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == revenant), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, Where(game, revenant));
        Assert.All(new[] { "Flying", "Deathtouch", "Lifelink" }, k => Assert.True(Has(game, bear, k), k));
    }

    [Fact]
    public void AbigaleStripsACreatureThenGivesItFlyingFirstStrikeAndLifelinkCounters()
    {
        var game = Started();
        var angel = Put(game, Cards.Named("Serra Angel"), 1);

        Put(game, Cards.Named("Abigale, Eloquent First-Year"), 0);
        Settle(game);

        Assert.False(Has(game, angel, "Vigilance"));
        Assert.All(new[] { "Flying", "FirstStrike", "Lifelink" }, k => Assert.True(Has(game, angel, k), k));
    }

    [Theory]
    [InlineData("firststrike", "FirstStrike")]
    [InlineData("first strike", "FirstStrike")]
    [InlineData("doublestrike", "DoubleStrike")]
    public void AKeywordCounterGivesItsKeywordHoweverItsNameIsRunTogether(string kind, string keyword)
    {
        // Found on the way: "firststrike" counters (Heightened Reflexes, Helica Glider, …) gave nothing.
        var game = Started();
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);

        game.Emit(new CountersChanged(bear, kind, 1));

        Assert.True(Has(game, bear, keyword));
    }
}
