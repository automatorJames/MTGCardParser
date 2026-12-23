namespace MTGRulesIR.Lowering;

/// <summary>
/// "Equipped creature gets +1/+0. It gets +3/+1 instead as long as an opponent has eight or more cards in their graveyard." (Mind Carver,
/// Precipitous Drop): of two standing effects, the second holds while its condition does, and the first while it doesn't.
/// </summary>
static class InsteadWhile
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select((ability, at) => ability switch
        {
            StaticAbility { While: null } first when at + 1 < abilities.Count && abilities[at + 1] is StaticAbility { Effect: Instead, While: { } held } =>
                first with { While = new Not(held) },
            StaticAbility { Effect: Instead { Effect: { } then }, While: not null } second when at > 0 && abilities[at - 1] is StaticAbility { While: null } =>
                second with { Effect = then },
            _ => ability,
        }).ToList();
}
