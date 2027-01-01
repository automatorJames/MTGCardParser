namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// "As this equipment becomes attached to a creature, choose a color" (Sanctuary Blade, Psychic Paper, Dinosaur Headdress): no triggered
    /// ability, though the rules IR holds it as one, but part of becoming attached, so the choice is made at once and nobody can respond to it.
    /// </summary>
    static bool ChoosesAsItHappens(TriggeredAbility ability) =>
        ability.Trigger is ObjectEvent { Subject: Self, Events: ["BecomesAttached"] } && ability.If is null
        && ability.Effect is ChooseEffect or Sequence { Steps: { Count: > 0 } } && (ability.Effect as Sequence)?.Steps.All(x => x is ChooseEffect) != false;

    /// <summary>Makes the choices of <see cref="ChoosesAsItHappens"/> among what has triggered, and takes them out of it. Whether there were any.</summary>
    bool ChooseAsItHappens(List<PendingTrigger> triggered)
    {
        var all = triggered.Where(x => x is { Delayed: null, Done: null } && ChoosesAsItHappens(x.Ability)).ToList();
        foreach (var choosing in all)

        {
            triggered.Remove(choosing);
            Interpreter.Execute(choosing.Ability.Effect, new EffectContext(this, choosing.Controller, choosing.Source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance),
                TriggerSubject: choosing.Subject));
        }
        return all.Count > 0;

    }
}
