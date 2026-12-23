namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Doc Aurlock, Grizzled Genius, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Doc Aurlock, Grizzled Genius</exampledoc>
[Fallback]
public class DocAurlockGrizzledGeniusRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["plotting cards from your hand costs {2} less"];

    // Plot costs you pay cost {2} less, the form of Catalyst Stone's flashback line.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Ability], [Keyword.Plot], new(You, "Activate"))),
            new(["{2}"]),
            "Less",
            "Pay"));
}
