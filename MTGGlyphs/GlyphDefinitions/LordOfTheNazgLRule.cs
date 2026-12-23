namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Lord of the Nazgûl, held whole with what it means.</summary>
/// <exampledoc>Lord of the Nazgûl</exampledoc>
[Fallback]
public class LordOfTheNazgLRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["wraiths you control have protection from ring-bearers"];

    // Every ring-bearer.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Wraith], Controller: YouControl)),
            Keywords: [new("Protection", Parameter: "ring bearers")]));
}
