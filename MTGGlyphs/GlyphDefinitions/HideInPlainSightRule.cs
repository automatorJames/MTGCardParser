namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hide in Plain Sight, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hide in Plain Sight</exampledoc>
/// <examplecapture>look at the top five cards of your library, cloak two of them, and put the rest on the bottom of your library in a random order</examplecapture>
[Fallback]
public class HideInPlainSightRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top five cards of your library, cloak two of them, and put the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    5,
                    Binding: "#1")),
            new Ir.KeywordAction(
                [new("Cloak")],
                Objects: new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                    2)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
