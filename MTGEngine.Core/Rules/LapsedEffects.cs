using MTGRulesIR.Lowering;

namespace MTGEngine.Core;

/// <summary>
/// "Target creature gets +0/+3 for as long as this artifact remains tapped" (Endoskeleton): once that has stopped being so the effect is
/// over (611.2b), and isn't back when the artifact is tapped again for another creature.
/// </summary>
public sealed partial class Game
{
    void EndLapsedEffects()
    {
        // (An effect for one combat, or for a turn's combat steps, waits for them.)
        foreach (var lapsed in State.Temporary.Where(x => x.While is not (null or DuringCombat or DuringCombatNumber) && !x.ActiveIn(State)).ToList())
            Emit(new TemporaryEffectEnded(lapsed));
    }

    /// <summary>
    /// "Gain control of target creature for as long as … this creature remains tapped" (Rubinia Soulsinger), when it was untapped after the
    /// ability was activated, even if it was tapped again: its time was over before it began, so it does nothing (611.2b).
    /// </summary>
    bool NeverBegins(Condition holds, ObjectId? source)
    {
        if (_resolvingItem < 0 || source is not { } tapped || !NodeWalker.Nodes(holds).Any(x => x is SourceTapped or Remains { State: "Tapped", Objects: Self }))
            return false;
        for (var i = _log.Count - 1; i >= 0 && _log[i] is not TurnBegan; i--)
            if (_log[i] is AbilityActivated activated && activated.Item.Id == _resolvingItem)
                return _log.Skip(i).Any(x => x is Untapped untapped && untapped.Object == tapped);
        return false;
    }
}
