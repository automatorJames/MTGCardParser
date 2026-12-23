namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Break the Ice, held whole with what it means.</summary>
/// <exampledoc>Break the Ice</exampledoc>
[Fallback]
public class BreakTheIceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target land that is snow or could produce {c}"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [CardType.Land],
                    With: [new Ir.QualifierChoice([Supertype.Snow, new("CouldProduceColorless", Vocabulary: "LandProduction")])]),
                Binding: "#1")));
}
