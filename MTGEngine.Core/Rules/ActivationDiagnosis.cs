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
        if (obj.Zone != Zone.Battlefield)
            return $"not on the battlefield ({obj.Zone})";
        var traits = Characteristics.Of(State, obj);
        if (traits.LostAbilities || traits.Cant("Activate"))
            return "can't activate";
        var abilities = traits.Abilities;
        if (index >= abilities.Count || abilities[index] is not ActivatedAbility activated)
            return "not an activated ability";
        if (traits.Cant("ActivateNonMana") && !OfMana(activated))
            return "can't activate";
        var limits = index + 1 < abilities.Count && abilities[index + 1] is ActivationLimits following ? following.Timings.ToList() : [];
        if (activated.Effect is AddMana && ManaPayment.PaysAutomatically(activated))
            return "mana ability";
        if (limits.Any(t => t.Kind == OpponentsOnly) && !State.OpponentsOf(obj.Controller).Contains(player))
            return "opponents only";
        if (limits.Any(t => t.Kind == EnchantedControllerOnly) && !ControlsEnchanted(obj, player))
            return "enchanted creature's controller only";
        if (limits.Any(t => t.Kind == OwnerOnly) && obj.Owner != player)
            return "its owner only";
        if (limits.FirstOrDefault(t => t.Kind == GiverOnly) is { Keyword: { } giver } && giver != player.Value.ToString())
            return "only who gave it the ability";
        if (limits.Any(t => t.Kind == OnlyWhileOnStack))
            return "only while on the stack";
        if (traits.Cant("ActivateTapCost") && Flatten(activated.Costs).Any(c => c is TapSelf))
            return "can't activate tap abilities";
        if (Withheld(activated.Effect, obj, player))
            return "withheld";
        if (limits.FirstOrDefault(t => !TimingAllows(t, obj, player)) is { } timing)
            return $"timing: {timing.Kind}" + (timing.If is { } condition ? $" {condition.GetType().Name}" : "");
        if (!CanPayCosts(obj, activated.Costs, player, activated.Effect, convoke: limits.Any(t => t.Kind == "Convoke")))
        {
            var failing = Flatten(activated.Costs).Where(c => !CanPayCosts(obj, [c], player, activated.Effect)).Select(Name).ToList();
            return "cost: " + (failing.Count == 0 ? "together" : string.Join(" + ", failing));
        }
        if (!TargetsAvailableForSomeX(activated, obj, player))
        {
            var empty = TargetSlots.Of([activated.Effect]).FirstOrDefault(slot => !slot.UpTo
                && TargetSlots.Candidates(slot, this, player, id, 0, new Dictionary<IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)).Count == 0);
            return "targets" + (empty is null ? "" : ": " + Describe(empty.Selector));
        }
        return null;

        static string Describe(Selector selector) => selector switch
        {
            ObjectSelector { Filter: var filter } => string.Join(" ", new[]
            {
                filter?.Zone is { } zone ? $"[{zone.Zone}]" : null,
                filter?.Qualifiers is { Count: > 0 } qs ? string.Join(" ", qs.Select(q => (q.Negated ? "non-" : "") + q.Quality)) : null,
                filter?.Kinds is { Count: > 0 } ks ? string.Join("/", ks.Select(k => k.Value)) : "object",
                filter?.Controller is { } controlled ? $"({controlled.GetType().Name})" : null,
                filter?.With is { Count: > 0 } with ? "with " + string.Join(",", with.Select(w => w.GetType().Name)) : null,
            }.Where(x => x is not null)),
            var other => other.GetType().Name,
        };

        static string Name(Cost cost) => cost switch
        {
            ActionCost { Action: var action } => action.GetType().Name,
            _ => cost.GetType().Name,
        };
    }
}
