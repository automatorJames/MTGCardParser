namespace MTGEngine.Core;

/// <summary>Abilities that trigger when a card is put into a graveyard "from anywhere".</summary>
public sealed partial class Game
{
    /// <summary>
    /// 603.6c: such an ability is never a leaves-the-battlefield ability and doesn't look back, so a permanent that leaves the battlefield together with the card
    /// isn't there to see it, whichever of the two is recorded first (the rulings of Planar Void, Bloodchief Ascension and Skola Grovedancer).
    /// </summary>
    static bool LeftWithIt(PendingTrigger trigger, IReadOnlyList<(GameEvent Event, GameState Before, GameState After)> pending, int at)
    {
        if (trigger.Delayed is not null || trigger.Source.Zone != Zone.Battlefield || pending[at].Event is not ZoneMoved { From: Zone.Battlefield, To: Zone.Graveyard }
            || trigger.Ability.Trigger is not ObjectEvent { Subject: not (null or Self), Events: { } events } || !events.All(x => x.EndsWith("GraveyardFromAnywhere", StringComparison.Ordinal)))
            return false;
        var id = trigger.Source.Id;
        if (pending[at].After.Object(id) is not { Zone: Zone.Battlefield })
            return true;
        for (var i = at + 1; i < pending.Count && (pending[i].Event is Destroyed || SacrificesRunOn(pending[i].Event)); i++)
            if (pending[i].Event is ZoneMoved { From: Zone.Battlefield } left && left.Object == id)
                return true;
        return false;
    }
}
