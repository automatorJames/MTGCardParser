using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Put target artifact or creature card … from an opponent's graveyard onto the battlefield tapped under your control. Then that player
/// mills x cards" (Geth, Lord of the Vault), "…, then exile that player's graveyard" (Nurgle's Conscription): that player is the opponent
/// whose graveyard it was, where the words had gone to who controls the card now, you.
/// </summary>
public static class TheirGraveyard
{
    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        text?.Contains("from an opponent's graveyard", StringComparison.OrdinalIgnoreCase) != true ? abilities
            : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
                node is Sequence { Steps: [ChangeZone { Objects: ObjectSelector { Filter.Zone: { Zone: "Graveyard", Owner: PlayerSelector { Kind: PlayerKind.AnyOpponent } } } } first, _, ..] } sequence
                    ? sequence with { Steps = [first, .. sequence.Steps.Skip(1).Select(step => (Effect)SelfReferenceRepair.Rewrite(step, Theirs))] } : node)).ToList();

    static IrNode Theirs(IrNode node) =>
        node is Reference { Binding: null, Text: "that player" } or PlayerSelector { Kind: PlayerKind.ThatPlayer } ? new PlayerSelector(PlayerKind.EachOpponent) : node;
}
