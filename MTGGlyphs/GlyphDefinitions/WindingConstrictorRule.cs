namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Winding Constrictor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Winding Constrictor</exampledoc>
[Fallback]
public class WindingConstrictorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would get one or more counters, you get that many plus one of each of those kinds of counters instead"];

    // 'of each of those kinds' not modeled on the counter spec.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.PutCounters(You, new(null, new Ir.Special("OneOrMore")))),
            new Ir.Instead(new Ir.PutCounters(You, new(null, new Ir.Arithmetic(new Ir.Special("ThatMany"), "Plus", 1))))));
}
