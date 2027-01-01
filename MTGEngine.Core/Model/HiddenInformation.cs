namespace MTGEngine.Core;

/// <summary>
/// What a player can't see, dealt again at random, so an agent looking ahead plays against what it could know rather
/// than the actual cards ("determinization"): each opponent's hand and library are shuffled together and dealt back
/// into the same number of cards in each, and the viewer's own library is put in a random order.
/// <para>
/// The cards change places, not the objects: each hidden object keeps its id, zone and position and takes another
/// hidden card's definition, so the state's bookkeeping stays whole. A card the viewer knows (<see cref="GameObject.IsKnownTo"/>:
/// revealed, looked at, scried, or returned to a hand from play) stays where it is. A card exiled face down that the viewer
/// doesn't know is dealt with its owner's hidden cards, and so is a face-down permanent another player controls: a manifested
/// card can be any of them, one cast face down only a card that can be (where a hidden one is left to change places with).
/// <para>
/// Without <c>deal</c>, an opponent's unseen cards are their actual cards in another order: the viewer knows their
/// decklist. With it, <c>deal(opponent, count, rng)</c> gives the cards for the opponent's unseen slots, from a guess at
/// their deck.
/// </para>
/// </para>
/// </summary>
public static class HiddenInformation
{
    /// <summary>A player's cards that the viewer can't see and doesn't know.</summary>
    static IEnumerable<ObjectId> Hidden(GameState state, PlayerState player, PlayerId viewer) =>
        (player.Id == viewer ? player.Library : player.Hand.AddRange(player.Library))
            .AddRange(player.Exile.Where(id => state.Objects.TryGetValue(id, out var exiled) && exiled.FaceDown))
            .Concat(state.Battlefield.Where(x => x.FaceDown && x.Owner == player.Id && x.Controller != viewer && !x.IsToken && (x.CopyLayers is null || x.CopyLayers.IsEmpty) && x.MeldedWith is null)
                .Select(x => x.Id))
            .Where(id => state.Objects.TryGetValue(id, out var obj) && !obj.IsKnownTo(viewer));

    /// <summary>The cards the viewer can't see and doesn't know, all players'.</summary>
    public static HashSet<ObjectId> Hidden(GameState state, PlayerId viewer) => [.. state.Players.SelectMany(x => Hidden(state, x, viewer))];

    public static GameState Redeal(GameState state, PlayerId viewer, Random rng, Func<PlayerId, int, Random, IReadOnlyList<CardDefinition>> deal = null) => Redeal(state, viewer, rng, deal, null);

    /// <param name="now">With a later position of the same game, the cards are dealt as the viewer knows them there: what has been drawn, turned up or looked at since stays where it was.
    /// What comes of it then follows from which cards are hidden and from <paramref name="rng"/> alone, not from how they lie.</param>
    public static GameState Redeal(GameState state, PlayerId viewer, Random rng, Func<PlayerId, int, Random, IReadOnlyList<CardDefinition>> deal, GameState now)
    {
        var unseen = now is null ? null : Hidden(now, viewer);
        var objects = state.Objects;
        foreach (var player in state.Players)
        {
            var hidden = Hidden(state, player, viewer).Where(x => unseen is null || unseen.Contains(x)).ToList();
            var cards = deal is not null && player.Id != viewer && deal(player.Id, hidden.Count, rng) is { } guessed && guessed.Count == hidden.Count
                ? guessed.Select(x => (Card: x, OriginalCard: (CardDefinition)null, FrontFace: (CardDefinition)null)).ToList()
                : hidden.Select(id => objects[id]).Select(x => (x.Card, x.OriginalCard, x.FrontFace)).ToList();
            if (now is not null)
                cards = [.. cards.OrderBy(x => x.Card.Name, StringComparer.Ordinal).ThenBy(x => x.OriginalCard?.Name, StringComparer.Ordinal)];
            // Fisher-Yates.
            for (var i = cards.Count - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
            // A permanent cast face down is a card that can be cast so.
            for (var i = 0; i < hidden.Count; i++)
                if (objects[hidden[i]] is { Zone: Zone.Battlefield } cast && cast.Chosen("Manifested") is null && !Game.CanBeFaceDown(cards[i].Card)
                    && Enumerable.Range(0, hidden.Count).Where(x => objects[hidden[x]].Zone != Zone.Battlefield && Game.CanBeFaceDown(cards[x].Card)).ToList() is { Count: > 0 } able)
                {
                    var j = able[rng.Next(able.Count)];
                    (cards[i], cards[j]) = (cards[j], cards[i]);
                }
            for (var i = 0; i < hidden.Count; i++)
                objects = objects.SetItem(hidden[i], objects[hidden[i]] with { Card = cards[i].Card, OriginalCard = cards[i].OriginalCard, FrontFace = cards[i].FrontFace });
        }
        // An opponent's sideboard is hidden too: the viewer doesn't know it, so it's left out, but for the companion they revealed.
        var outside = state.Outside?.Where(x => x.Value.Owner == viewer || x.Value.IsKnownTo(viewer)).ToImmutableDictionary();
        return state with { Objects = objects, Outside = outside };
    }
}
