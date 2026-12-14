using MTGRulesIR.Model;

namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// For tools: why the activated ability at <paramref name="index"/> of a permanent isn't offered to its controller now, in the
    /// order <see cref="LegalActions"/> checks it ("mana ability", "timing: …", "cost: …", "targets"); null when nothing found
    /// stands in its way.
    /// </summary>
    public string WhyNotActivatable(ObjectId id, int index, PlayerId player)
    {
        if (State.Object(id) is not { } obj)
            return "gone";
        var traits = Characteristics.Of(State, obj);
        if (traits.LostAbilities || traits.Cant("Activate") || traits.Cant("ActivateNonMana"))
            return "can't activate";
        var abilities = traits.Abilities;
        if (index >= abilities.Count || abilities[index] is not ActivatedAbility activated)
            return "not an activated ability";
        var limits = index + 1 < abilities.Count && abilities[index + 1] is ActivationLimits following ? following.Timings.ToList() : [];
        if (activated.Effect is AddMana && ManaPayment.PaysAutomatically(activated))
            return "mana ability";
        if (Withheld(activated.Effect, obj, player))
            return "withheld";
        if (limits.FirstOrDefault(t => !TimingAllows(t, obj, player)) is { } timing)
            return $"timing: {timing.Kind}";
        if (!CanPayCosts(obj, activated.Costs, player, activated.Effect, convoke: limits.Any(t => t.Kind == "Convoke")))
        {
            var failing = Flatten(activated.Costs).Where(c => !CanPayCosts(obj, [c], player, activated.Effect)).Select(Name).ToList();
            return "cost: " + (failing.Count == 0 ? "together" : string.Join(" + ", failing));
        }
        if (!TargetsAvailableForSomeX(activated, obj, player))
            return "targets";
        return null;

        static string Name(Cost cost) => cost switch
        {
            ActionCost { Action: var action } => action.GetType().Name,
            _ => cost.GetType().Name,
        };
    }
}
