using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "For each opponent, you may put up to one target creature card from that player's graveyard onto the battlefield" (Sepulchral Primordial;
/// Tasha, the Witch Queen): targets are chosen before any opponent is "that player", so the card is one of an opponent's graveyard. Only the
/// controller's own had been offered.
/// </summary>
public static class ThatPlayersGraveyard
{
    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is ForEachOf { Count: CountOf { Of: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Player) }], Qualifiers: [{ Quality: "Opponent" }] } } } } each
            ? each with { Effect = (Effect)SelfReferenceRepair.Rewrite(each.Effect, Theirs) } : node)).ToList();

    static IrNode Theirs(IrNode node) =>
        node is ObjectSelector { Quantifier: Quantifier.Target, Filter: { Zone: { Zone: "Graveyard", Owner: PlayerSelector { Kind: PlayerKind.ThatPlayer } } zone } filter } target
            ? target with { Filter = filter with { Zone = zone with { Owner = new PlayerSelector(PlayerKind.AnyOpponent) } } } : node;
}
