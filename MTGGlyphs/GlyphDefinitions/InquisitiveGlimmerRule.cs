namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Inquisitive Glimmer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Inquisitive Glimmer</exampledoc>
[Fallback]
public class InquisitiveGlimmerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["unlock costs you pay cost {1} less"];

    // Unlock costs you pay cost {1} less, the form of Catalyst Stone's flashback line.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Ability], [new("Unlock", Vocabulary: "Keyword")], new(You, "Activate"))),
            new(["{1}"]),
            "Less",
            "Pay"));
}
