using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and twenty-five: entering transformed, and spells other than the first each turn (override batch 120).
/// </summary>
public sealed class EngineRoundTwoHundredTwentyFiveTests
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

    static void Cast(Game game, ObjectId spell)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    [Fact]
    public void IchneumonDruidPunishesTheSecondInstantOnly()
    {
        var game = Started();
        Put(game, Cards.Named("Ichneumon Druid"), 1);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var first = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        var second = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);

        Cast(game, first);
        Assert.Equal(20, game.State.Player(P0).Life);
        Cast(game, second);
        Assert.Equal(16, game.State.Player(P0).Life);
    }

    [Fact]
    public void CurseOfShakenFaithHitsEachSpellAfterTheFirst()
    {
        var game = Started();
        var curse = Put(game, Cards.Named("Curse of Shaken Faith"), 1, Zone.Hand);
        game.Emit(new ZoneMoved(curse, Zone.Hand, Zone.Battlefield, P1, AttachToPlayer: P0));
        Put(game, Bear(), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var first = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        var second = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);

        Cast(game, first);
        Assert.Equal(20, game.State.Player(P0).Life);
        Cast(game, second);
        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void CorruptionOfTowashiDrawsWhenAPermanentYouControlTransforms()
    {
        var game = Started();
        Put(game, Cards.Named("Corruption of Towashi"), 0);
        Settle(game);
        var egg = Put(game, Cards.Named("Biolume Egg // Biolume Serpent"), 0);
        var hand = game.State.Player(P0).Hand.Count;

        game.Emit(new Transformed(egg));
        Settle(game);

        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void CorruptionOfTowashiDrawsWhenAPermanentEntersTransformed()
    {
        var game = Started();
        Put(game, Cards.Named("Corruption of Towashi"), 0);
        Settle(game);
        var egg = Put(game, Cards.Named("Biolume Egg // Biolume Serpent"), 0);
        var hand = game.State.Player(P0).Hand.Count;

        Assert.True(game.Sacrifice(P0, egg));
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        var serpent = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Biolume Serpent");
        Assert.True(serpent.Transformed);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }
}
