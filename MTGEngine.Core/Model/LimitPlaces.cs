namespace MTGEngine.Core;

/// <summary>
/// The engine reads an activated ability's limits ("activate only as a sorcery") as the one ability right after it. What stands
/// between them in the card's text goes behind them here, and limits said twice become one.
/// </summary>
static class LimitPlaces
{
    public static IEnumerable<Ability> Set(IEnumerable<Ability> abilities)
    {
        var list = abilities.ToList();
        for (var i = 0; i + 2 < list.Count; i++)
        {
            if (list[i] is not (ActivatedAbility or ZoneAbility) || list[i + 2] is not ActivationLimits { ForCasting: false } limits)
                continue;
            switch (list[i + 1])
            {
                // "This ability costs {1} less to activate for each quest counter on this enchantment. Activate only as a sorcery."
                case StaticAbility { Effect: { } change } when MTGRulesIR.Lowering.NodeWalker.Nodes(change).Any(x => x is CostModification { Spells: SelfAbility }):
                // "Choose a color. Whenever this creature becomes blocked by a creature of that color this turn, destroy that creature. Activate only as a sorcery."
                case TriggeredAbility when limits.Timings.All(x => x.Kind == nameof(TimingKind.SorcerySpeed)):
                    (list[i + 1], list[i + 2]) = (limits, list[i + 1]);
                    break;
                // Equip is at sorcery speed by itself: "equip {0}. Activate only once each turn."
                case ActivationLimits { ForCasting: false } own:
                    list[i + 1] = own with { Timings = [.. own.Timings, .. limits.Timings.Where(x => !own.Timings.Contains(x))] };
                    list.RemoveAt(i + 2);
                    break;
            }
        }
        return list;
    }
}
