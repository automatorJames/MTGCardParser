using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "That player chooses target player who has more life than they do … the first player may have this enchantment deal
/// 1 damage to the second player": "the second player" is the one targeted, but binds like "the first player", to the
/// player the ability began with. Where an ability targets one player, "the second player" is given that target's
/// binding.
/// </summary>
public static class SecondPlayer
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability =>
        {
            var nodes = NodeWalker.Nodes(ability).ToList();
            if (!nodes.Any(n => n is Reference { Text: "the second player" }))
                return ability;
            var targets = nodes.OfType<ObjectSelector>()
                .Where(x => x is { Quantifier: Quantifier.Target, Binding: not null, Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] })
                .Select(x => x.Binding).Distinct().ToList();
            return targets is [var binding]
                ? (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Reference { Text: "the second player" } second ? second with { Binding = binding } : node)
                : ability;
        }).ToList();
}
