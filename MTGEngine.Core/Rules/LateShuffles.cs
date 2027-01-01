using MTGRulesIR.Lowering;

namespace MTGEngine.Core;

/// <summary>
/// The one shuffle of "Search your library for a Vehicle card, reveal it, and put it into your hand. … Then shuffle" (From Father to Son) and of "if you
/// search your library this way, shuffle" (Dovin's Dismissal): the search leaves it to the sentence that says so, or the library would be
/// shuffled twice, which whatever watches for shuffles sees (Cosi's Trickster). Where that sentence isn't carried out (it stands in a branch not
/// taken), the library is shuffled when the spell or ability has done all it does.
/// </summary>
public sealed partial class Game
{
    /// <summary>Whose libraries have been searched and not shuffled yet, and who controls the spell or ability that did.</summary>
    ImmutableDictionary<PlayerId, PlayerId?> _owedShuffles = ImmutableDictionary<PlayerId, PlayerId?>.Empty;

    /// <summary>Shuffles a library after a search that says nothing of it itself: now, or when the rest of what is resolving does.</summary>
    internal void ShuffleAfterSearch(PlayerId player)
    {
        if (State.Stack.LastOrDefault(x => x.Id == _resolvingItem) is { } item && item.Effects.SelectMany(NodeWalker.Nodes).Any(x => x is Shuffle))
            _owedShuffles = _owedShuffles.SetItem(player, item.Controller);
        else
            Shuffle(player);
    }

    ImmutableDictionary<PlayerId, PlayerId?> TakeOwedShuffles()
    {
        var owed = _owedShuffles;
        _owedShuffles = _owedShuffles.Clear();
        return owed;
    }

    void MakeOwedShuffles()
    {
        foreach (var player in _owedShuffles.Keys.OrderBy(x => x.Value).ToList())
            Shuffle(player);
    }

    PlayerId? OwedBy(PlayerId player) => _owedShuffles.GetValueOrDefault(player);

    void NoShuffleOwed(PlayerId player) => _owedShuffles = _owedShuffles.Remove(player);
}
