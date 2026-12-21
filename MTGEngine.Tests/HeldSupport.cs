namespace MTGEngine.Tests;

/// <summary>An agent for the Held… tests: targets in the order <c>pick</c> gives (all candidates by default), yes to every question, the <c>one</c>-th option of each choice, <c>number</c> (else the most) for each number.</summary>
sealed class HeldAgent(Func<GameState, ChooseTargets, IEnumerable<TargetRef>> pick = null, Func<ChooseOne, int> one = null, int? number = null) : IDecisionMaker
{
    public DecisionResponse Decide(GameState state, Decision decision) =>
        decision switch
        {
            ChooseTargets targets => DecisionResponse.Of((pick?.Invoke(state, targets) ?? targets.Candidates).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseNumber asked => new DecisionResponse(Number: number is { } n ? Math.Clamp(n, asked.Min, asked.Max) : asked.Max),
            ChooseOne chosen => new DecisionResponse(one?.Invoke(chosen) ?? 0),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
}

/// <summary>Shared set-up for the Held… test classes (wave-3 agent F): a game on the first player's main phase, cards put and cast, abilities activated.</summary>
static class Held
{
    public static readonly PlayerId P0 = new(0);
    public static readonly PlayerId P1 = new(1);

    public static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    public static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new HeldAgent(), second ?? new HeldAgent(), 0);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    public static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    /// <summary>Four mana of each color in the first player's pool.</summary>
    public static void Flush(Game game)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(P0, color, 4));
    }

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    public static ObjectId Cast(Game game, CardDefinition card)
    {
        Flush(game);
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    /// <summary>The first player's first ability of <paramref name="source"/> (or the first whose text starts so), activated and resolved.</summary>
    public static void Activate(Game game, ObjectId source, string starting = null)
    {
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && (starting is null || x.Text.StartsWith(starting, StringComparison.Ordinal))), P0);
        Settle(game);
    }

    public static bool CanActivate(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    public static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    public static CardDefinition Creature(string name, string subtype, int power = 2, int toughness = 2) =>
        new(name, ManaCost.Parse("{1}{G}"), [], ["Creature"], [subtype], power, toughness, null, [], [], []);

    public static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    /// <summary>Targets the other player's things first.</summary>
    public static IEnumerable<TargetRef> OthersFirst(GameState state, ChooseTargets targets) =>
        targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value)?.Controller == targets.Player ? 1 : 0);
}
