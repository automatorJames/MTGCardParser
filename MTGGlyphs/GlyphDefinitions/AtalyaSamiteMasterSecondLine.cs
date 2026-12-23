namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Atalya, Samite Master, held whole with what it means.</summary>
/// <exampledoc>Atalya, Samite Master</exampledoc>
[WholeLine]
public class AtalyaSamiteMasterSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• prevent the next x damage that would be dealt to target creature this turn. spend only white mana on x"];

    // The mode; its "spend only white mana on x" is the cost line's.
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.PreventDamage(
            new Ir.Variable("X"),
            To: new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
            Duration: new Ir.ThisTurn()));
}
