using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and eighty-seven: override batch 90 — tokens that enter blocking — and "creature attacking you".
/// </summary>
public sealed class EngineRoundOneHundredEightySevenTests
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

    [Fact]
    public void FlashFoliageMakesASaprolingBlockingTheTargetAttacker()
    {
        var game = Started();
        var giant = Put(game, Cards.Named("Hill Giant"), 1);
        game.Emit(new AttackersDeclared(P1, [giant]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        Flush(game);
        var before = Hand(game, P0);

        CastOnly(game, Cards.Named("Flash Foliage"));
        Settle(game);

        var saproling = game.State.Battlefield.Single(x => x.IsToken && x.Controller == P0);
        Assert.Equal(giant, saproling.Blocking);
        Assert.True(History.WasBlocked(game.State, giant));
        Assert.True(game.State.Object(giant).Attacking);
        Assert.Equal(before + 1, Hand(game, P0));
    }

    [Fact]
    public void BrimazsBlockingCatEntersBlockingTheSameCreature()
    {
        // Found on the way: the cat entered, but not blocking.
        var game = Started();
        var brimaz = Put(game, Cards.Named("Brimaz, King of Oreskos"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 1);
        game.Emit(new AttackersDeclared(P1, [giant]));
        game.Emit(new BlockersDeclared(P0, [(brimaz, giant)]));
        Settle(game);

        var cat = game.State.Battlefield.Single(x => x.IsToken && x.Controller == P0);
        Assert.Equal(giant, cat.Blocking);
        // A creature put onto the battlefield blocking was never declared as a blocker: Brimaz's trigger doesn't go again.
        Assert.Single(game.State.Battlefield, x => x.IsToken);
    }

    // Found on the way: "creature attacking you" matched nothing, as the filter looked for the player among objects.
    [Fact]
    public void BlessedReversalCountsTheCreaturesAttackingYou()
    {
        var game = Started();
        var giant = Put(game, Cards.Named("Hill Giant"), 1);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        Put(game, Cards.Named("Grizzly Bears"), 1);
        game.Emit(new AttackersDeclared(P1, [giant, bear]));
        Flush(game);

        CastOnly(game, Cards.Named("Blessed Reversal"));
        Settle(game);

        Assert.Equal(26, game.State.Player(P0).Life);
    }

    [Fact]
    public void BoardedWindowShrinksOnlyCreaturesAttackingYou()
    {
        var game = Started();
        Put(game, Cards.Named("Boarded Window"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 1);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        game.Emit(new AttackersDeclared(P1, [giant]));

        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(giant)).Power);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }

    [Fact]
    public void SnowFortressCanTargetACreatureAttackingYou()
    {
        var game = Started();
        var fortress = Put(game, Cards.Named("Snow Fortress"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        game.Emit(new AttackersDeclared(P1, [bear]));
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == fortress).MaxBy(x => x.Index), P0);
        Settle(game);

        Assert.Equal(1, game.State.Object(bear).Damage);
    }
}
