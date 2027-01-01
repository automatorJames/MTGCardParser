using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "2+ | {1}, {t}, sacrifice a land: draw two cards. You may play an additional land this turn." (Hearthhull, the Worldseed), "3+ | whenever you
/// cast an artifact spell, draw a card. Put a charge counter on this spacecraft." (Uthros Research Craft): what follows the first sentence of a
/// spacecraft's or planet's row is done by the ability in that row. The grammar gives the row its first sentence only (as it does a die's,
/// <see cref="DieRows"/>), and the others, abilities of the permanent's own, were never done.
/// </summary>
public static class StationRows
{
    public static List<Ability> Restore(List<Ability> abilities, IReadOnlyList<int> reminders)
    {
        if (reminders.Count > 0 || abilities is not [StationThresholdRow { Ability: ActivatedAbility or TriggeredAbility } row, EffectLine, ..])
            return abilities;
        var after = abilities.Skip(1).TakeWhile(x => x is EffectLine).Select(x => ((EffectLine)x).Effect).ToList();
        Effect All(Effect first) => new Sequence([.. first is Sequence { Steps: var said } ? said : [first], .. after.SelectMany(x => x is Sequence { Steps: var more } ? more : [x])]);
        Ability whole = row.Ability is ActivatedAbility activated ? activated with { Effect = All(activated.Effect) }
            : row.Ability is TriggeredAbility triggered ? triggered with { Effect = All(triggered.Effect) } : null;
        return [row with { Ability = whole }, .. abilities.Skip(1 + after.Count)];
    }
}
