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
}
