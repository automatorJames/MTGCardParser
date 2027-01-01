namespace MTGEngine.Core;

/// <summary>An ability transforms its own permanent once, however often it was set up meanwhile.</summary>
public sealed partial class Game
{
    /// <summary>
    /// Whether a permanent has transformed since its own ability, now resolving, was put onto the stack, or, for a delayed triggered ability,
    /// since that was created: it then doesn't transform it again (701.27f: two creatures dead, Archangel Avacyn turns once).
    /// </summary>
    public bool TransformedSinceResolvingBegan(ObjectId id)
    {
        if (State.Stack.FirstOrDefault(x => x.Id == ResolvingItem) is not { Spell: null } item)
            return false;
        for (var i = _log.Count - 1; i >= 0; i--)
            switch (_log[i])
            {
                case Transformed turned when turned.Object == id:
                    return true;
                case DelayedTriggerCreated created when item.DelayedId == created.Trigger.Id:
                case Triggered put when item.DelayedId is null && put.Item.Id == item.Id:
                case AbilityActivated activated when activated.Item.Id == item.Id:
                case TurnBegan when item.DelayedId is null:
                    return false;
            }
        return false;
    }
}
