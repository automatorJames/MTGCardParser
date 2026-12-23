namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Opposition Agent, held whole with what it means.</summary>
/// <exampledoc>Opposition Agent</exampledoc>
[WholeLine]
public class OppositionAgentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["while an opponent is searching their library, they exile each card they find. you may play those cards for as long as they remain exiled, and you may spend mana as though it were mana of any color to cast them"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.ExilesWhatOpponentsFind());
}
