namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Balancing Act, held whole with what it means.</summary>
/// <exampledoc>Balancing Act</exampledoc>
[WholeLine]
public class BalancingActLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player chooses a number of permanents they control equal to the number of permanents controlled by the player who controls the fewest, then sacrifices the rest. each player discards cards the same way"];

    // Each player keeps as many permanents as the player with the fewest has and sacrifices the rest; then cards in hand the same way.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                Steps(
                    new Ir.ChooseEffect(
                        Player(Ir.PlayerKind.EachPlayer),
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Permanent], Controller: new(new Ir.Reference(null, "they"))),
                                new Ir.Extreme(
                                    "Count",
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Permanent], Controller: new(Player(Ir.PlayerKind.ThatPlayer)))),
                                    "Least"),
                                Binding: "#1")]),
                    new Ir.Sacrifice(Player(Ir.PlayerKind.EachPlayer), new Ir.ObjectSelector(Ir.Quantifier.Rest, null)))),
            new Ir.SpellAbility(
                Steps(
                    new Ir.ChooseEffect(
                        Player(Ir.PlayerKind.EachPlayer),
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference(null, "they"))),
                                new Ir.Extreme(
                                    "Count",
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer)))),
                                    "Least"),
                                Binding: "#2")]),
                    new Ir.Discard(
                        Player(Ir.PlayerKind.EachPlayer),
                        new Ir.Special("All"),
                        new(
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])))]))))]);
}
