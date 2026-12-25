using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// How good a position is for a player: the score a searching agent gives the end of each rollout, and the thing step 5
/// tunes. A sum of named terms (<see cref="EvaluationTerms"/>), each a value worked out for every player (life, cards in
/// hand, creatures, …), weighted separately for the player's own side and for the opponents' side, in units of about one
/// card in hand: score = Σ mine·value(me) − theirs·value(opponents, averaged). A game won is <see cref="Win"/>, lost
/// <c>−Win</c>.
/// <para>
/// Separate weights for each side let a personality care more about one side than the other (an aggressive wizard
/// weighs the opponent's life more than its own), and make the weights a plain vector for tuning. Adding a term for a new
/// mechanic is one entry in <see cref="EvaluationTerms.Standard"/>; nothing else changes.
/// </para>
/// </summary>
public sealed class BoardEvaluator
{
    /// <summary>The score of a game won: beyond any position's.</summary>
    public const double Win = 1000;

    public IReadOnlyList<EvaluationTerm> Terms { get; }

    /// <summary>Each term's weights, by name: (for the player's own side, for the opponents' side).</summary>
    public ImmutableDictionary<string, (double Mine, double Theirs)> Weights { get; }

    /// <summary>The score difference that makes a win about 73% likely (one logistic unit): see <see cref="WinProbability"/>. The default, 5.5, goes with the fitted weights of <see cref="EvaluationTerms.Standard"/> (evalcheck, 2026-12-02).</summary>
    public double Scale { get; }

    /// <summary>
    /// Each term's weights for the player's role in the matchup (<see cref="Matchup.Role"/>), added to <see cref="Weights"/>
    /// times the role: more for the beatdown (+1), less for the control (−1), unchanged in a mirror. Empty when roles don't count.
    /// </summary>
    public ImmutableDictionary<string, (double Mine, double Theirs)> RoleWeights { get; }

    public BoardEvaluator(IReadOnlyList<EvaluationTerm> terms, IReadOnlyDictionary<string, (double Mine, double Theirs)> weights = null, double scale = 5.5,
        IReadOnlyDictionary<string, (double Mine, double Theirs)> roleWeights = null)
    {
        Terms = terms;
        Weights = terms.ToImmutableDictionary(x => x.Name, x => weights?.GetValueOrDefault(x.Name, (x.Weight, x.Weight)) ?? (x.Weight, x.Weight));
        Scale = scale;
        RoleWeights = (roleWeights ?? ImmutableDictionary<string, (double, double)>.Empty)
            .Where(x => terms.Any(t => t.Name == x.Key) && (x.Value.Mine != 0 || x.Value.Theirs != 0)).ToImmutableDictionary();
    }

    public static BoardEvaluator Default { get; } = new(EvaluationTerms.Standard);

    /// <summary>A learned model scoring positions in place of the weighted terms (<see cref="WithLearned"/>), or null.</summary>
    public LearnedModel Learned { get; private init; }

    /// <summary>These terms scored by a learned model: its log-odds times <see cref="Scale"/>, so <see cref="WinProbability"/> is the model's. The model's features must be these terms' and <see cref="PositionFeatures"/>.</summary>
    public BoardEvaluator WithLearned(LearnedModel model)
    {
        var expected = Terms.SelectMany(x => new[] { $"{x.Name}.mine", $"{x.Name}.theirs" }).Concat(PositionFeatures.Names).ToList();
        if (!model.Names.SequenceEqual(expected))
            throw new FormatException($"the model's features ({model.Names.Count}) aren't this build's ({expected.Count}): first difference at {model.Names.Zip(expected).TakeWhile(x => x.First == x.Second).Count()}");
        return new(Terms, Weights, Scale, RoleWeights) { Learned = model };
    }

    /// <summary>A learned model that reads the cards, in place of the weighted terms (<see cref="WithCards"/>), or null.</summary>
    public CardModel Cards { get; private init; }

    /// <summary>As <see cref="WithLearned"/>, with a model that reads the cards in the position too.</summary>
    public BoardEvaluator WithCards(CardModel model)
    {
        if (!model.Features.SequenceEqual(Terms.SelectMany(x => new[] { $"{x.Name}.mine", $"{x.Name}.theirs" }).Concat(PositionFeatures.Names)))
            throw new FormatException("the model's summary numbers aren't this build's: train it anew");
        return new(Terms, Weights, Scale, RoleWeights) { Cards = model };
    }

    /// <summary>Whether a creature held down counts for less (<see cref="Standing"/>), and whether cards it may play from exile count as cards in hand (<see cref="Standing.Playable"/>).</summary>
    public bool Held { get; private init; }
    public bool Exiled { get; private init; }

    /// <summary>Whether a face-down creature counts for some of what it can be turned up to (<see cref="Standing.Hidden"/>).</summary>
    public bool Hidden { get; private init; }

    /// <summary>Whether the clock counts only the power no blocker can stop, and for less (<see cref="BoardView.Reaching"/>).</summary>
    public bool Through { get; private init; }

    /// <summary>Whether a library counts for how soon it may run out from about fifteen cards down, not only the last five (<see cref="EvaluationTerms.DwindlingCost"/>).</summary>
    public bool Dwindling { get; private init; }

    /// <summary>Whether a permanent that will be a creature when its time counters are gone counts as part of that creature (<see cref="BoardView.Arriving"/>).</summary>
    public bool Arriving { get; private init; }

    /// <summary>This evaluator seeing them, or not. A learned model's numbers were made without either, and stay as they are.</summary>
    public BoardEvaluator Seeing(bool held, bool exiled, bool hidden = false, bool through = false, bool dwindling = false, bool arriving = false) =>
        Learned is not null || Cards is not null || held == Held && exiled == Exiled && hidden == Hidden && through == Through && dwindling == Dwindling && arriving == Arriving ? this : new(Terms, Weights, Scale, RoleWeights) { Held = held, Exiled = exiled, Hidden = hidden, Through = through, Dwindling = dwindling, Arriving = arriving };

    /// <summary>The same terms with some weights changed.</summary>
    public BoardEvaluator With(IReadOnlyDictionary<string, (double Mine, double Theirs)> weights, double? scale = null,
        IReadOnlyDictionary<string, (double Mine, double Theirs)> roleWeights = null) =>
        new(Terms, Weights.SetItems(weights), scale ?? Scale, roleWeights ?? RoleWeights);

    /// <summary>The weights and scale as JSON: <c>{"Scale": 1, "Weights": {"Life": [mine, theirs], …}}</c>.</summary>
    public string ToJson() =>
        System.Text.Json.JsonSerializer.Serialize(
            new WeightsFile(Scale, Weights.OrderBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => new[] { x.Value.Mine, x.Value.Theirs }),
                RoleWeights.Count == 0 ? null : RoleWeights.OrderBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => new[] { x.Value.Mine, x.Value.Theirs })),
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true });

    /// <summary>These terms with the weights and scale read from <see cref="ToJson"/>'s form; terms it doesn't name keep their weights.</summary>
    public BoardEvaluator WithJson(string json)
    {
        if (CardModel.IsModel(json))
            return WithCards(CardModel.FromJson(json));
        if (LearnedModel.IsModel(json))
            return WithLearned(LearnedModel.FromJson(json));
        var file = System.Text.Json.JsonSerializer.Deserialize<WeightsFile>(json) ?? throw new FormatException("no weights");
        var unknown = file.Weights.Keys.Concat(file.Roles?.Keys ?? Enumerable.Empty<string>()).Where(x => !Weights.ContainsKey(x)).Distinct().ToList();
        if (unknown.Count > 0)
            throw new FormatException($"unknown terms: {string.Join(", ", unknown)}");
        return With(file.Weights.ToDictionary(x => x.Key, x => (x.Value[0], x.Value[1])), file.Scale,
            (file.Roles ?? []).ToDictionary(x => x.Key, x => (x.Value[0], x.Value[1])));
    }

    sealed record WeightsFile(double Scale, Dictionary<string, double[]> Weights, Dictionary<string, double[]> Roles = null);

    /// <summary>The same weights with only some terms: an ablation, or a simpler evaluator to compare against.</summary>
    public BoardEvaluator Only(Func<EvaluationTerm, bool> keep) => new(Terms.Where(keep).ToList(), Weights, Scale, RoleWeights);

    /// <summary>How good <paramref name="state"/> is for <paramref name="player"/>: positive when ahead.</summary>
    public double Score(GameState state, PlayerId player)
    {
        if (Outcome(state, player) is { } final)
            return final;
        if (Learned is not null)
            return Scale * Learned.Logit([.. Features(state, player), .. PositionFeatures.Of(state, player)]);
        if (Cards is not null)
            return Scale * Cards.Logit([.. Features(state, player), .. PositionFeatures.Of(state, player)], PositionCards.Of(state, player));
        var board = new BoardView(state, Held, Exiled, Hidden, Through, Dwindling, Arriving);
        var opponents = board.Opponents(player);
        var score = 0.0;
        var role = RoleWeights.Count == 0 ? 0 : Matchup.Role(state, player);
        foreach (var term in Terms)
        {
            var (mine, theirs) = Weights[term.Name];
            if (role != 0 && RoleWeights.TryGetValue(term.Name, out var shift))
                (mine, theirs) = (mine + role * shift.Mine, theirs + role * shift.Theirs);
            if (mine == 0 && theirs == 0)
                continue;
            score += mine * term.Value(board, player);
            if (opponents.Count > 0)
                score -= theirs * opponents.Average(x => term.Value(board, x));
        }
        return score;
    }

    /// <summary>The score as a chance of winning, from 0 to 1: a logistic of the score over <see cref="Scale"/>.</summary>
    public double WinProbability(GameState state, PlayerId player) => Logistic(Score(state, player) / Scale);

    public static double Logistic(double x) => 1 / (1 + Math.Exp(-x));

    /// <summary>Each term's value for the player and (averaged) for the opponents, and what it adds to the score: for reading why a position scores as it does.</summary>
    public IReadOnlyList<(string Term, double Mine, double Theirs, double Contribution)> Explain(GameState state, PlayerId player)
    {
        var board = new BoardView(state, Held, Exiled, Hidden, Through, Dwindling, Arriving);
        var opponents = board.Opponents(player);
        return Terms.Select(term =>
        {
            var mine = term.Value(board, player);
            var theirs = opponents.Count == 0 ? 0 : opponents.Average(x => term.Value(board, x));
            var (wMine, wTheirs) = Weights[term.Name];
            return (term.Name, mine, theirs, wMine * mine - wTheirs * theirs);
        }).ToList();
    }

    /// <summary>The raw values, each term's for the player then for the opponents: the features a tuner fits weights to.</summary>
    public double[] Features(GameState state, PlayerId player)
    {
        var board = new BoardView(state);
        var opponents = board.Opponents(player);
        var features = new double[Terms.Count * 2];
        for (var i = 0; i < Terms.Count; i++)
        {
            features[2 * i] = Terms[i].Value(board, player);
            features[2 * i + 1] = opponents.Count == 0 ? 0 : opponents.Average(x => Terms[i].Value(board, x));
        }
        return features;
    }

    /// <summary>±<see cref="Win"/> once the game is decided for the player (lost, or every opponent lost); null while it's still going (a game ended at its turn limit is judged on the board).</summary>
    public static double? Outcome(GameState state, PlayerId player)
    {
        if (state.Player(player).Lost || state.Over && state.Winner is { } winner && winner != player)
            return -Win;
        if (state.Winner == player || state.Players.All(x => x.Id == player || x.Lost))
            return Win;
        return null;
    }
}

/// <summary>One thing the evaluation counts: its name, its default weight for both sides, and its value for a player.</summary>
public sealed record EvaluationTerm(string Name, double Weight, Func<BoardView, PlayerId, double> Value, string Description);

/// <summary>A state with each player's permanents and their current characteristics worked out once, for the terms to share.</summary>
/// <param name="held">Creatures held down are taken for what they are still worth.</param>
/// <param name="hidden">Face-down creatures count for some of what they can be turned up to.</param>
/// <param name="exiled">Cards a player may play from exile count as cards.</param>
/// <param name="through">The clock counts what gets past the blockers.</param>
/// <param name="dwindling">A library running low counts before its last five cards.</param>
/// <param name="arriving">What will be a creature once its time counters are gone counts as part of one.</param>
public sealed class BoardView(GameState state, bool held = false, bool exiled = false, bool hidden = false, bool through = false, bool dwindling = false, bool arriving = false)
{
    public GameState State { get; } = state;

    readonly Dictionary<ObjectId, double> _shares = [];

    /// <summary>What is left of a creature's worth: all of it, or less while it's held down (<see cref="Standing.Share"/>).</summary>
    public double Share((GameObject Object, Characteristics Traits) creature)
    {
        if (!held)
            return 1;
        if (!_shares.TryGetValue(creature.Object.Id, out var share))
            _shares[creature.Object.Id] = share = Standing.Share(State, creature.Object, creature.Traits);
        return share;
    }

    /// <summary>What a face-down creature may yet be, over the 2/2 it is.</summary>
    public double Unseen(GameObject creature) => hidden && creature.FaceDown ? Standing.Hidden(State, creature) : 0;

    /// <summary>The cards a player may play from exile, in cards in hand.</summary>
    public double Playable(PlayerId player) => exiled ? Standing.Playable(State, player) : 0;

    /// <summary>
    /// What a permanent that isn't a creature yet, for the time counters on it (impending), counts for as one: the creature it will be, 15% less
    /// for each turn to come. Judged as any enchantment, 0.6, an impending Overlord was passed over for a Meat Locker (which won 15 points
    /// less often in strong hands); in 5,390 deals of recorded games one on the table went with winning like 2.7 points of creature more than that.
    /// </summary>
    public double Arriving((GameObject Object, Characteristics Traits) permanent) =>
        arriving && !permanent.Traits.IsCreature && permanent.Object is { FaceDown: false, Card.IsCreature: true } coming && coming.CountersOf("time") is > 0 and var turns
            ? Search.Spending.Printed(coming.Card) * Math.Pow(0.85, turns) : 0;

    readonly Dictionary<PlayerId, List<(GameObject Object, Characteristics Traits)>> _permanents = [];

    /// <summary>The permanents a player controls, with their characteristics as they are now.</summary>
    public List<(GameObject Object, Characteristics Traits)> Permanents(PlayerId player)
    {
        if (!_permanents.TryGetValue(player, out var list))
            _permanents[player] = list = State.Battlefield.Where(x => x.Controller == player).Select(x => (x, Characteristics.Of(State, x))).ToList();
        return list;
    }

    /// <summary>Whether the clock counts what gets past the blockers.</summary>
    public bool Through => through;

    /// <summary>Whether a library running low counts before its last five cards.</summary>
    public bool Dwindling => dwindling;

    /// <summary>
    /// The power of the attackers left when each creature of the opponent's that can block stops the strongest it can: more attackers than
    /// blockers, evasion, and part of a trampler's. What is tapped will have untapped by the player's next attack, but for the defender's
    /// creatures when that attack comes first.
    /// </summary>
    public double Reaching(PlayerId player, PlayerId defender, IEnumerable<(GameObject Object, Characteristics Traits)> attackers)
    {
        var next = State.ActivePlayer != player;
        var blockers = Creatures(defender).Where(x => !(next && x.Object.Tapped) && !x.Traits.Cant("Block") && Share(x) >= Standing.HeldDown).ToList();
        var fliers = blockers.Count(x => x.Traits.HasKeyword("Flying") || x.Traits.HasKeyword("Reach"));
        var ground = blockers.Count - fliers;
        var reaching = 0.0;
        foreach (var (power, traits) in attackers.Select(x => (Power: Math.Max(0, x.Traits.Power) * (x.Traits.HasKeyword("DoubleStrike") ? 2 : 1), x.Traits)).OrderByDescending(x => x.Power))
        {
            var need = traits.HasKeyword("Menace") ? 2 : 1;
            if (traits.HasKeyword("Unblockable") || traits.HasKeyword("CantBeBlocked") || traits.Cant("BeBlocked") || (traits.HasKeyword("Flying") ? fliers : fliers + ground) < need)
            {
                reaching += power;
                continue;
            }
            var walkers = traits.HasKeyword("Flying") ? 0 : Math.Min(ground, need);
            (ground, fliers) = (ground - walkers, fliers - (need - walkers));
            reaching += traits.HasKeyword("Trample") ? 0.4 * power : 0;
        }
        return reaching;
    }

    public IEnumerable<(GameObject Object, Characteristics Traits)> Creatures(PlayerId player) => Permanents(player).Where(x => x.Traits.IsCreature);

    public List<PlayerId> Opponents(PlayerId player) => State.OpponentsOf(player).ToList();
}
