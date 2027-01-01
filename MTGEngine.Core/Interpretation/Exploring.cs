namespace MTGEngine.Core;

/// <summary>Exploring (701.44).</summary>
public static class Exploring
{
    /// <summary>
    /// Has a permanent explore: its controller reveals their top card, a land to their hand; else it gets a +1/+1 counter, no card having been
    /// revealed (an empty library) as well, and the card may go to the graveyard. One that has left the battlefield explores all the same
    /// (701.44c), and "whenever a creature you control explores" triggers, but there's nothing to put a counter on.
    /// </summary>
    public static void Explore(Game game, ObjectId? explorer, PlayerId otherwise)
    {
        if (explorer is { } acting)
            game.BeforeActing("Explore", acting);
        var scout = explorer is { } id ? game.State.Object(id) is { Zone: Zone.Battlefield } here ? here : game.State.LastKnownOf(id) ?? game.State.Object(id) : null;
        var player = scout?.Controller ?? otherwise;
        ObjectId? top = game.State.Player(player).Library is [var first, ..] ? first : null;
        // 701.44a: the card is revealed, land or not, so both players see what was explored.
        if (top is { } revealed)
            game.Emit(new Revealed([revealed], By: explorer));
        if (top is { } land && game.State.Object(land).Card.IsLand)
            game.MoveToZone(land, Zone.Hand, player);
        else
        {
            if (explorer is { } growing && game.State.Object(growing) is { Zone: Zone.Battlefield })
                game.Emit(new CountersChanged(growing, "+1/+1", 1));
            if (top is { } other && game.Decide(new YesNo(player, $"Explore: put {game.State.Object(other).Card.Name} into your graveyard?")).Yes)
                game.MoveToZone(other, Zone.Graveyard);
        }
        game.Emit(new KeywordActionTaken("Explore", player, explorer, top));
    }
}
