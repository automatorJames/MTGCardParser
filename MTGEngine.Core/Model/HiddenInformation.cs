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
    public static GameState Redeal(GameState state, PlayerId viewer, Random rng, Func<PlayerId, int, Random, IReadOnlyList<CardDefinition>> deal = null)
    {
        var objects = state.Objects.ToBuilder();
        foreach (var player in state.Players)
        {
            var hidden = (player.Id == viewer ? player.Library : player.Hand.AddRange(player.Library))
                .AddRange(player.Exile.Where(id => objects.TryGetValue(id, out var exiled) && exiled.FaceDown))
                .Concat(state.Battlefield.Where(x => x.FaceDown && x.Owner == player.Id && x.Controller != viewer && !x.IsToken && (x.CopyLayers is null || x.CopyLayers.IsEmpty) && x.MeldedWith is null)
                    .Select(x => x.Id))
                .Where(id => objects.TryGetValue(id, out var obj) && !obj.IsKnownTo(viewer))
                .ToList();
            var cards = deal is not null && player.Id != viewer && deal(player.Id, hidden.Count, rng) is { } guessed && guessed.Count == hidden.Count
                ? guessed.Select(x => (Card: x, OriginalCard: (CardDefinition)null, FrontFace: (CardDefinition)null)).ToList()
                : hidden.Select(id => objects[id]).Select(x => (x.Card, x.OriginalCard, x.FrontFace)).ToList();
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
                objects[hidden[i]] = objects[hidden[i]] with { Card = cards[i].Card, OriginalCard = cards[i].OriginalCard, FrontFace = cards[i].FrontFace };
        }
        // An opponent's sideboard is hidden too: the viewer doesn't know it, so it's left out.
        var outside = state.Outside?.Where(x => x.Value.Owner == viewer).ToImmutableDictionary();
        return state with { Objects = objects.ToImmutable(), Outside = outside };
    }
}
