namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wheel and Deal, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wheel and Deal</exampledoc>
[Fallback]
public class WheelAndDealRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["any number of target opponents each discard their hands, then draw seven cards"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Discard(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([PlayerIdentity.Opponent]), new Ir.Special("AnyNumber"), Binding: "#1"),
                new Ir.Special("All")),
            new Ir.Draw(new Ir.Reference("#1", "those players"), 7)));
}
