using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and eighty-eight: "attached to you", for curses, and counter counts said with "or fewer", and a static's "otherwise".
/// </summary>
public sealed class EngineRoundOneHundredEightyEightTests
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
    public void WitchbaneOrbDestroysOnlyTheCursesAttachedToYou()
    {
        // Found on the way: "curses attached to you" matched nothing, as the filter looked for the player among objects.
        var game = Started();
        var onMe = Put(game, Cards.Named("Curse of Bloodletting"), 1, Zone.Hand);
        game.Emit(new ZoneMoved(onMe, Zone.Hand, Zone.Battlefield, P1, AttachToPlayer: P0));
        var onThem = Put(game, Cards.Named("Curse of Bloodletting"), 0, Zone.Hand);
        game.Emit(new ZoneMoved(onThem, Zone.Hand, Zone.Battlefield, P0, AttachToPlayer: P1));

        Put(game, Cards.Named("Witchbane Orb"), 0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, onMe));
        Assert.Equal(Zone.Battlefield, Where(game, onThem));
    }

    [Fact]
    public void VraskaBetrayalsStingTopsATargetPlayerUpToNinePoisonCounters()
    {
        var game = Started();
        var vraska = Put(game, Cards.Named("Vraska, Betrayal's Sting"), 0);
        game.Emit(new CountersChanged(vraska, "loyalty", 9));
        game.Emit(new PoisonChanged(P1, 3));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == vraska).MaxBy(x => x.Index), P0);
        Settle(game);

        Assert.Equal(9, game.State.Player(P1).Poison);
    }

    // Found on the way: a counter count said with "or fewer" or "fewer than" was judged as "or more".
    [Fact]
    public void GarrukRelentlessTransformsOnlyAtTwoOrFewerLoyalty()
    {
        var game = Started();
        var garruk = Put(game, Cards.Named("Garruk Relentless // Garruk, the Veil-Cursed"), 0);
        Settle(game);
        Assert.Equal(3, game.State.Object(garruk).CountersOf("loyalty"));
        Assert.False(game.State.Object(garruk).Transformed);

        game.Emit(new CountersChanged(garruk, "loyalty", -1));
        Settle(game);

        Assert.True(game.State.Object(garruk).Transformed);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void EvolvedSpinodermHasTrampleOnlyWithTwoOrFewerOilCounters(int oil, bool trample)
    {
        var game = Started();
        var spinoderm = Put(game, Cards.Named("Evolved Spinoderm"), 0);
        game.Emit(new CountersChanged(spinoderm, "oil", oil - game.State.Object(spinoderm).CountersOf("oil")));

        var traits = Characteristics.Of(game.State, game.State.Object(spinoderm));
        Assert.Equal(trample, traits.HasKeyword("Trample"));
        Assert.Equal(!trample, traits.HasKeyword("Hexproof"));
    }

    // Found on the way: an "otherwise" after a static's "as long as" never applied.
    [Theory]
    [InlineData("Grizzly Bears", -1, -1)]
    [InlineData("Gravedigger", 5, 5)]
    public void ClutchOfUndeathGrowsAZombieAndShrinksAnythingElse(string name, int power, int toughness)
    {
        var game = Started();
        var creature = Put(game, Cards.Named(name), 1);
        var clutch = Put(game, Cards.Named("Clutch of Undeath"), 0);
        game.Emit(new Attached(clutch, creature));

        var traits = Characteristics.Of(game.State, game.State.Object(creature));
        Assert.Equal((power, toughness), (traits.Power, traits.Toughness));
    }
}
