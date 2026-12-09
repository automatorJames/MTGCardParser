using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventeen: life for one colored mana of a spell, the defilers (override batch 112).
/// </summary>
public sealed class EngineRoundTwoHundredSeventeenTests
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

    static CardDefinition Elk() => Cards.Vanilla("Elk", "{1}{G}{G}", 3, 3);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DefilerOfVigorTradesTwoLifeForAGreenMana(bool defiler)
    {
        var game = Started();
        if (defiler)
            Put(game, Cards.Named("Defiler of Vigor"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var elk = Put(game, Elk(), 0, Zone.Hand);

        Assert.Equal(defiler, CanCast(game, elk));
        if (!defiler)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == elk), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, elk));
        Assert.Equal(18, game.State.Player(P0).Life);
        // "Whenever you cast a green permanent spell, put a +1/+1 counter on each creature you control."
        Assert.Equal(1, game.State.Battlefield.Single(x => x.Card.Name == "Defiler of Vigor").CountersOf("+1/+1"));
    }

    [Fact]
    public void TheDefilersLifeIsOnlyForItsColor()
    {
        var game = Started();
        Put(game, Cards.Named("Defiler of Vigor"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var knight = Put(game, Cards.Vanilla("Knight", "{W}{W}", 2, 2), 0, Zone.Hand);

        Assert.False(CanCast(game, knight));
    }

    [Fact]
    public void TheDefilerTakesOnlyColoredMana()
    {
        var game = Started();
        Put(game, Cards.Named("Defiler of Vigor"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var ox = Put(game, Cards.Vanilla("Ox", "{2}{G}", 3, 3), 0, Zone.Hand);

        Assert.False(CanCast(game, ox));
        Put(game, Cards.Basic("Plains"), 0);
        Assert.True(CanCast(game, ox));
    }

    [Fact]
    public void NoLifeNoDiscount()
    {
        var game = Started();
        Put(game, Cards.Named("Defiler of Vigor"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        game.Emit(new LifeChanged(P0, -19, "test"));
        var elk = Put(game, Elk(), 0, Zone.Hand);

        Assert.False(CanCast(game, elk));
    }
}
