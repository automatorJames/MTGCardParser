namespace MTGEngine.Core;

/// <summary>
/// "You may play lands and cast spells from other players' graveyards this turn as though those cards were in your graveyard" (Shaman's Trance): no
/// card can be played for that alone, as none can from your own graveyard. What lets you play it there does: its flashback, or Yawgmoth's Will.
/// </summary>
public sealed partial class Game
{
    /// <summary>The restriction noted on the spell that made its controller (<see cref="TemporaryEffect.WhileController"/>) play from their graveyards so.</summary>
    const string TheirGraveyardsAsYours = nameof(TheirGraveyardsAsYours);

    internal void PlayFromTheirGraveyardsAsYours(ObjectId source, PlayerId player) =>
        Emit(new TemporaryEffectAdded(new TemporaryEffect(source, 0, 0, [], State.Turn, Restrictions: [TheirGraveyardsAsYours], WhileController: player, Standing: true)));

    bool PlaysFromTheirGraveyards(PlayerId player) =>
        State.Temporary.Any(x => x.Standing && x.WhileController == player && x.Restrictions?.Contains(TheirGraveyardsAsYours) == true && x.ActiveIn(State));

    /// <summary>Whether a card is where <paramref name="player"/> may play it if they may from their graveyard.</summary>
    bool AsInGraveyardOf(PlayerId player, GameObject card) =>
        card.Zone == Zone.Graveyard && (card.Owner == player || PlaysFromTheirGraveyards(player));

    /// <summary>The cards of others that are for <paramref name="player"/> to play as though in their graveyard.</summary>
    IEnumerable<ObjectId> TheirGraveyards(PlayerId player) =>
        PlaysFromTheirGraveyards(player) ? State.Players.Where(x => x.Id != player).SelectMany(x => x.Graveyard) : [];
}
