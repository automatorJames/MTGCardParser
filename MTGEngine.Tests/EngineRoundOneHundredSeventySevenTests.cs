using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and seventy-seven: transfigure, and override batch 82 — creatures of the color just chosen.
/// </summary>
public sealed class EngineRoundOneHundredSeventySevenTests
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
    public void FleshwritherTransfiguresIntoACreatureCardWithItsManaValue()
    {
        var game = Started();
        var fleshwrither = Put(game, Cards.Named("Fleshwrither"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Library);
        var giant = Put(game, Cards.Named("Hill Giant"), 0, Zone.Library);
        Flush(game);

        var transfigure = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == fleshwrither).ToList();
        game.Take(Assert.Single(transfigure), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, fleshwrither));
        Assert.Equal(Zone.Battlefield, Where(game, giant));
        Assert.Equal(Zone.Library, Where(game, bears));
    }

    /// <summary>Activates its permanent's ability at the first chance, choosing <paramref name="color"/>; attacks with that permanent alone; never blocks, recording the blocks it could make.</summary>
    sealed class Activator(string color = null) : IDecisionMaker
    {
        bool _done;

        public ObjectId? Source { get; set; }

        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Legal { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction act when !_done && act.Options.FindIndex(x => x is ActivateAbility a && a.Source == Source) is var i and >= 0:
                    _done = true;
                    return DecisionResponse.Choose(i);
                case ChooseOne one:
                    return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => string.Equals(x, color, StringComparison.OrdinalIgnoreCase))));
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates.Where(x => x == Source));
                case ChooseBlockers blockers:
                    Legal = blockers.LegalBlocks;
                    return new DecisionResponse(Blocks: []);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse(Blocks: []);
            }
        }
    }

    [Fact]
    public void SungoldSentinelCantBeBlockedByCreaturesOfTheColorChosen()
    {
        var us = new Activator("Green");
        var them = new Activator();
        var game = Started(us, them);
        var sentinel = Put(game, Cards.Named("Sungold Sentinel"), 0);
        us.Source = sentinel;
        Put(game, Cards.Named("Grizzly Bears"), 0);
        Put(game, Cards.Named("Ornithopter"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var green = Put(game, Cards.Named("Grizzly Bears"), 1);
        var white = Put(game, Cards.Named("Elite Vanguard"), 1);

        game.PlayTurn(P0);

        Assert.NotNull(them.Legal);
        Assert.Contains((white, sentinel), them.Legal);
        Assert.DoesNotContain((green, sentinel), them.Legal);
    }
}
