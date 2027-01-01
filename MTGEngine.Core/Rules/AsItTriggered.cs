namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>What was so before the state-based actions just performed, and how many of the events waiting to be heard had happened by then; null if nothing was done.</summary>
    (GameState State, int Heard)? _beforeActions;

    /// <summary>
    /// 603.4: an intervening "if" is asked as the event happens, before the state-based actions that follow it. "Whenever this creature deals
    /// damage, if there are four or more card types among cards in your graveyard" (Angel of Deliverance) doesn't see the creature that
    /// died of the same damage. Only for conditions on what lies in a zone or is controlled, which those actions change.
    /// </summary>
    bool HeldAsItTriggered(PendingTrigger trigger, GameState then)
    {
        var condition = trigger.Ability.If ?? InterveningIf(trigger.Ability.Effect);
        return condition is not (CountCondition or CompareCount { Count: DistinctCount or CountOf } or Controls or CompareControl or ThereAre or HandSize)
            || Conditions.Evaluate(condition, new EffectContext(this, trigger.Controller, trigger.Source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance),
                TriggerSubject: trigger.Subject, Last: trigger.Subject is { } about ? [about] : null, LastAmount: trigger.Amount ?? 0, Frozen: then)) != false;
    }
}
