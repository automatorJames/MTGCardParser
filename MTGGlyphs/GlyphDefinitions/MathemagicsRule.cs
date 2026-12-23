namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mathemagics, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mathemagics</exampledoc>
[Fallback]
public class MathemagicsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player draws 2ˣ cards"];

    // Two to the power of X.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Draw(
            new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
            new Ir.Arithmetic(2, "Power", new Ir.Variable("X"))));
}
