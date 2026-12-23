namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Piracy, held whole with what it means.</summary>
/// <exampledoc>Piracy</exampledoc>
[WholeLine]
public class PiracyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, you may tap lands you don't control for mana. spend this mana only to cast spells"];

    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.TapsOthersLands(You, new Ir.UntilPhase(new("EndOfTurn"))));
}
