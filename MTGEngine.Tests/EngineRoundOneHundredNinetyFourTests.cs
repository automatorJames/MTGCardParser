using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and ninety-four: override batch 93, a mode that lasts into your next turn and a behold whose card is read.
/// </summary>
public sealed class EngineRoundOneHundredNinetyFourTests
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

    /// <summary>Answers "choose one" from a script and then with the first option, takes the targets it hasn't taken before first, and says yes.</summary>
    sealed class ScriptedAgent(params int[] picks) : IDecisionMaker
    {
        readonly Queue<int> _picks = new(picks);
        readonly HashSet<TargetRef> _taken = [];

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => Take(state, targets),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(Math.Min(_picks.Count > 0 ? _picks.Dequeue() : 0, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };

        DecisionResponse Take(GameState state, ChooseTargets targets)
        {
            var chosen = targets.Candidates
                .OrderBy(x => _taken.Contains(x) ? 1 : 0)
                .ThenBy(x => x.IsAbility ? 0 : x.IsPlayer ? 1 : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                .Take(targets.Max)
                .ToList();
            _taken.UnionWith(chosen);
            return DecisionResponse.Of(chosen);
        }
    }

    [Fact]
    public void SeasonOfTheBoldsSpellTriggerLastsIntoYourNextTurn()
    {
        // {p}{p}{p} then {p}{p}: whenever you cast a spell until the end of your next turn, 2 damage to up to one target creature.
        var game = Started(new ScriptedAgent(2, 1));
        var bear = Put(game, Bear(), 1);
        Put(game, Bear(), 0, Zone.Library);
        Put(game, Bear(), 0, Zone.Library);
        Flush(game);
        CastOnly(game, Cards.Named("Season of the Bold"));
        Settle(game);
        Assert.Equal(2, game.State.Objects.Values.Count(x => x.Owner == P0 && x.Zone == Zone.Exile));
        Assert.Equal(Zone.Battlefield, Where(game, bear));

        Flush(game);
        CastOnly(game, Bear("Second"));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bear));
    }

    [Theory]
    [InlineData(false, 2, Zone.Battlefield)]
    [InlineData(true, 6, Zone.Graveyard)]
    public void MonstrousEmergenceDealsThePowerOfTheCreatureBeheld(bool revealWurm, int damage, Zone wurmEnds)
    {
        var game = Started(new ScriptedAgent());
        if (revealWurm)
            Put(game, Cards.Vanilla("Wurm", "{4}{G}{G}", 6, 4), 0, Zone.Hand);
        else
            Put(game, Bear(), 0);
        var target = Put(game, Cards.Vanilla("Target", "{4}{G}{G}", 6, 4), 1);
        Flush(game);

        CastOnly(game, Cards.Named("Monstrous Emergence"));
        Settle(game);

        Assert.Equal(wurmEnds, Where(game, target));
        if (wurmEnds == Zone.Battlefield)
            Assert.Equal(damage, game.State.Object(target).Damage);
    }
}
