namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Doppelgang, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Doppelgang</exampledoc>
[Fallback]
public class DoppelgangRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each of x target permanents, create x tokens that are copies of that permanent"];

    // X target permanents, creating X token copies of each (Interpreter.CreateTokens loops over every original in TokenCopy.Of).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.CreateTokens(
            new Ir.TokenCopy(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent]), new Ir.Variable("X"), Binding: "#1")),
            new Ir.Variable("X")));
}
