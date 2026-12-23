namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Barrin's Unmaking, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Barrin's Unmaking</exampledoc>
/// <examplecapture>return target permanent to its owner's hand if that permanent shares a color with the most common color among all permanents or a color tied for most common</examplecapture>
[Fallback]
public class BarrinsUnmakingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return target permanent to its owner's hand if that permanent shares a color with the most common color among all permanents or a color tied for most common"];

    // Uses SharesMostCommonColor condition on the targeted permanent.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.SharesMostCommonColor(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent]), Binding: "#1")),
            new Ir.ChangeZone(
                new Ir.Reference("#1", "that permanent"),
                new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its"))))));
}
