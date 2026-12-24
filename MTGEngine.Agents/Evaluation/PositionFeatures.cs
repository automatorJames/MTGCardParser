using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// A position from one player's side as raw numbers for a learned evaluation: what the standard terms
/// (<see cref="BoardEvaluator.Features"/>) leave out. The player's hand by role, both sides' mana, creatures and
/// graveyards, the turn, and both decks' profiles (<see cref="DeckProfile"/>). Fair: of the opponent's hidden cards only
/// their number counts, and the opponent's profile comes from the cards the player has seen.
/// </summary>
public static class PositionFeatures
{
    public static IReadOnlyList<string> Names { get; } =
    [
        "hand.creatures", "hand.counters", "hand.removal", "hand.flow", "hand.other", "hand.lands", "hand.castable",
        "lands.mine", "lands.theirs", "untapped.mine", "untapped.theirs",
        "creatures.mine", "creatures.theirs", "power.mine", "power.theirs", "biggest.mine", "biggest.theirs", "fliers.mine", "fliers.theirs",
        "graveyard.mine", "graveyard.theirs", "graveyardcreatures.mine", "graveyardcreatures.theirs",
        "hand.theirs", "turn", "active", "seen.theirs",
        .. Profile("mine"), .. Profile("theirs"),
    ];

    static IEnumerable<string> Profile(string side) =>
        Enum.GetNames<DeckKind>().Select(x => $"kind.{x}.{side}").Concat([$"profile.creatures.{side}", $"profile.interaction.{side}", $"profile.manavalue.{side}"]);

    public static double[] Of(GameState state, PlayerId player)
    {
        var board = new BoardView(state);
        PlayerId? opponent = state.OpponentsOf(player).Select(x => (PlayerId?)x).FirstOrDefault();
        var me = state.Player(player);
        var hand = me.Hand.Select(state.Object).Where(x => x is not null).Select(x => x.Card).ToList();
        var lands = Lands(state, player);
        int Roles(params Role[] roles) => hand.Count(x => !x.IsLand && roles.Contains(CardRoles.Of(x)));
        var features = new List<double>
        {
            hand.Count(x => x.IsCreature),
            Roles(Role.Counter),
            Roles(Role.Removal, Role.Sweeper),
            Roles(Role.CardFlow),
            hand.Count(x => !x.IsLand && !x.IsCreature && CardRoles.Of(x) is not (Role.Counter or Role.Removal or Role.Sweeper or Role.CardFlow)),
            hand.Count(x => x.IsLand),
            hand.Count(x => !x.IsLand && x.ManaCost.ManaValue <= lands + 1),
            lands,
            opponent is { } o1 ? Lands(state, o1) : 0,
            Untapped(board, player),
            opponent is { } o2 ? Untapped(board, o2) : 0,
        };
        foreach (var getter in new Func<PlayerId, double>[]
                 {
                     p => board.Creatures(p).Count(),
                     p => board.Creatures(p).Sum(x => Math.Max(0, x.Traits.Power)),
                     p => board.Creatures(p).Select(x => Math.Max(0, x.Traits.Power)).DefaultIfEmpty().Max(),
                     p => board.Creatures(p).Count(x => x.Traits.HasKeyword("Flying")),
                     p => state.Player(p).Graveyard.Count,
                     p => state.Player(p).Graveyard.Count(id => state.Object(id) is { Card.IsCreature: true }),
                 })
        {
            features.Add(getter(player));
            features.Add(opponent is { } them ? getter(them) : 0);
        }
        var seen = Seen(state, player, opponent);
        features.Add(opponent is { } other ? state.Player(other).Hand.Count : 0);
        features.Add(state.Turn);
        features.Add(state.ActivePlayer == player ? 1 : 0);
        features.Add(seen.Count);
        features.AddRange(ProfileFeatures(Deck(state, player)));
        features.AddRange(ProfileFeatures(seen));
        return [.. features];
    }

    // (A land lying face down is a creature, and no one but its controller knows that it is a land.)
    static int Lands(GameState state, PlayerId player) => state.Battlefield.Count(x => x.Controller == player && x.Card.IsLand && !x.FaceDown);

    static int Untapped(BoardView board, PlayerId player) =>
        board.Permanents(player).Count(x => !x.Object.Tapped && EvaluationTerms.IsManaSource(x.Object, x.Traits));

    /// <summary>The player's own deck: every card they own (they know their list).</summary>
    static List<CardDefinition> Deck(GameState state, PlayerId player) =>
        state.Objects.Values.Where(x => x.Owner == player && !x.Card.IsToken).Select(x => x.OriginalCard ?? x.Card).ToList();

    /// <summary>The opponent's cards the player has seen: in public zones, or revealed.</summary>
    static List<CardDefinition> Seen(GameState state, PlayerId player, PlayerId? opponent) =>
        opponent is not { } them ? [] :
        state.Objects.Values.Where(x => x.Owner == them && !x.Card.IsToken && !x.FaceDown
                && (x.Zone is Zone.Battlefield or Zone.Graveyard or Zone.Exile || x.IsKnownTo(player)))
            .Select(x => x.OriginalCard ?? x.Card).ToList();

    static IEnumerable<double> ProfileFeatures(List<CardDefinition> cards)
    {
        if (cards.Count == 0)
            return new double[Enum.GetValues<DeckKind>().Length + 3];
        var profile = DeckProfile.Of(cards);
        return Enum.GetValues<DeckKind>().Select(x => profile.Kind == x ? 1.0 : 0)
            .Concat([profile.Creatures, profile.Interaction, profile.ManaValue]);
    }
}
