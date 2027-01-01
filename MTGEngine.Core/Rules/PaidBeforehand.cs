using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>Pay so that a delayed trigger never triggers ("unless they pay {1} before that step"): a special action, any time the one it asks has priority.</summary>
public sealed record PayBeforehand(int Trigger, ObjectId? Source, string Cost) : LegalAction { public override string ToString() => $"pay {Cost} for {Source}"; }

/// <summary>
/// "That player loses 1 life at the beginning of their next draw step unless they pay {1} before that draw step" (Nafs Asp): they may pay whenever
/// they have priority until that step begins, once for each such trigger, and it doesn't use the stack. Paid, the trigger is gone; once it
/// has triggered it is no longer among those waiting, and nothing stops it.
/// </summary>
public sealed partial class Game
{
    IEnumerable<LegalAction> BeforehandActions(PlayerId player)
    {
        foreach (var waiting in State.DelayedTriggers)
            if (waiting.Effect is UnlessPaid { Beforehand: true, Payment.Cost: PayMana { Symbols: var symbols } } unless && ManaCost.Parse(string.Concat(symbols)) is var cost
                && Interpreter.Payer(unless, AsItWaits(State, waiting)) == player && ManaPayment.CanPay(State, player, cost))
                yield return new PayBeforehand(waiting.Id, waiting.Source, cost.ToString());
    }

    void Pay(PayBeforehand action, PlayerId player)
    {
        if (!BeforehandActions(player).Contains(action) || !PayMana(player, ManaCost.Parse(action.Cost)))
            return;
        Emit(new DelayedTriggerRemoved(action.Trigger));
        Emit(new UnlessPaidDecided(player, action.Source, true, action.Cost));
    }

    /// <summary>What a delayed trigger's effect speaks of, before it has triggered.</summary>
    static EffectContext AsItWaits(GameState state, DelayedTrigger waiting) =>
        EffectContext.Snapshot(state, waiting.Controller, waiting.Source) with
        {
            TriggerSubject = waiting.Subject, Last = waiting.Subject is { } about ? [about] : null, Bindings = waiting.Bindings?.ToDictionary(x => x.Key, x => x.Value),
        };

    /// <summary>What <paramref name="action"/> pays off: what it is, before which step and in whose turn, and whom or what it strikes otherwise; null where it's gone.</summary>
    public static (Effect Otherwise, string Step, PlayerId Whose, TargetRef? Struck)? PaidOff(GameState state, PayBeforehand action)
    {
        if (state.DelayedTriggers.FirstOrDefault(x => x.Id == action.Trigger) is not { When: PhaseEvent { At: { Whose: var whose, Phase: var step } }, Effect: UnlessPaid { Effect: var otherwise } } waiting)
            return null;
        // ("That player" is told outright once the trigger waits for the step: PinnedTargets.)
        static TargetRef? Told(Selector selector) => selector is PinnedTargets { Refs: [var one, ..] } ? one : null;
        var struck = Told(otherwise switch { LoseLife lost => lost.Player, PutCounters put => put.Objects, DealDamage { Portions: [var dealt, ..] } => dealt.To, _ => null }) ?? waiting.Subject;
        return (otherwise, step, whose is null or PlayerSelector { Kind: PlayerKind.You } ? waiting.Controller : Told(whose)?.Player ?? struck?.Player ?? waiting.Controller, struck);
    }

    /// <summary>Whether the step it has to be paid before comes next, as far as priority goes: nobody has any in the untap step, so an upkeep's price is paid in the end step before it.</summary>
    public static bool LastChanceToPay(GameState state, PayBeforehand action) =>
        PaidOff(state, action) is { Step: var step, Whose: var whose }
        && (step == "Upkeep" ? state.Step == Step.End && state.ActivePlayer != whose : state.Step == Step.Upkeep && state.ActivePlayer == whose);
}
