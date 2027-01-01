using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Each opponent exiles a creature with the greatest power among creatures that player controls" (Olórin's Searing Light), "for each opponent,
/// choose a creature with the greatest power among creatures that player controls" (Highcliff Felidar): one of that player's creatures. A
/// sacrifice is always of one's own; an exile or a choice had taken yours as well, where it was the strongest you control.
/// </summary>
public static class OneOfTheirStrongest
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            PlayerDoes { Effect: Exile { Objects: ObjectSelector objects } exile } does => does with { Effect = exile with { Objects = Theirs(objects, PlayerKind.ThatPlayer) } },
            ForEachOf { Effect: ChooseEffect { From: [ObjectSelector objects] } choose, Count: CountOf { Of: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Player) }], Qualifiers: [{ Quality: "Opponent", Negated: false }] } } } } each =>
                each with { Effect = choose with { From = [Theirs(objects, PlayerKind.EachOpponent)] } },
            _ => node,
        })).ToList();

    static ObjectSelector Theirs(ObjectSelector objects, PlayerKind whose) =>
        objects.Filter is { Controller: null, Zone: null, With: { } with } filter
            && with.OfType<HasExtreme>().Select(x => (x.Among as ObjectSelector)?.Filter?.Controller).FirstOrDefault(x => x is { Player: Reference { Binding: null }, Relation: "Control", Negated: false }) is { } control
            ? objects with { Filter = filter with { Controller = control with { Player = new PlayerSelector(whose) } } } : objects;
}
