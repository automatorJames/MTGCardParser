namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Liliana of the Veil, held whole with what it means.</summary>
/// <exampledoc>Liliana of the Veil</exampledoc>
[WholeLine]
public class LilianaOfTheVeilLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−6]: separate all permanents target player controls into two piles. that player sacrifices all permanents in the pile of their choice"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -6,
        Steps(
            new Ir.SeparateIntoPiles(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Permanent],
                        Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1")))),
                2,
                By: You),
            new Ir.Sacrifice(
                new Ir.Reference("#1", "that player"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Permanent],
                        With: [
                            new Ir.Related(
                                Ir.Relation.Among,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(new Ir.Reference("#1", "their"))])))])))));
}
