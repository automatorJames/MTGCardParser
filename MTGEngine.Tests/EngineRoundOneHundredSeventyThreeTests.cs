using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and seventy-three: override batch 79 — a card of an opponent's choice.
/// </summary>
public sealed class EngineRoundOneHundredSeventyThreeTests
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

    /// <summary>Picks the first or the last of whatever it's offered; says yes; passes priority.</summary>
    sealed class Picker(bool last) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(last ? targets.Candidates.Reverse().Take(targets.Max) : targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void MausoleumTurnkeyReturnsTheCreatureCardAnOpponentChooses()
    {
        // We'd take the first; the opponent picks the last.
        var game = Started(new Picker(last: false), new Picker(last: true));
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        var giant = Put(game, Cards.Named("Hill Giant"), 0, Zone.Graveyard);

        Put(game, Cards.Named("Mausoleum Turnkey"), 0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bears));
        Assert.Equal(Zone.Hand, Where(game, giant));
    }

    [Fact]
    public void TasigurReturnsTheNonlandCardAnOpponentChooses()
    {
        var game = Started(new Picker(last: false), new Picker(last: true));
        var tasigur = Put(game, Cards.Named("Tasigur, the Golden Fang"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        var giant = Put(game, Cards.Named("Hill Giant"), 0, Zone.Graveyard);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == tasigur), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bears));
        Assert.Equal(Zone.Hand, Where(game, giant));
    }
}
