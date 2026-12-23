namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Aven Courier, held whole with what it means.</summary>
/// <exampledoc>Aven Courier</exampledoc>
[Fallback]
public class AvenCourierRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put a counter of that kind on target permanent you control if it doesn't have a counter of that kind on it"];

    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.HasCountersCondition(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent], Controller: YouControl), Binding: "#1"),
            new("OfTheChosenKind", 1),
            true,
            "Has"),
        new Ir.PutCounters(new Ir.Reference("#1", "it"), new("OfTheChosenKind", 1)));
}
