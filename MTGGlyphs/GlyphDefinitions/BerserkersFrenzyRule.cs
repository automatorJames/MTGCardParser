namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Berserker's Frenzy, held whole with what it means.</summary>
/// <exampledoc>Berserker's Frenzy</exampledoc>
[Fallback]
public class BerserkersFrenzyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["roll two d20 and ignore the lower roll"];

    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.RollDice(You, 2, 20, 1));
}
