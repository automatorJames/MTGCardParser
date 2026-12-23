namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Emblazoned Golem, held whole with what it means.</summary>
/// <exampledoc>Emblazoned Golem</exampledoc>
[WholeLine]
public class EmblazonedGolemLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spend only colored mana on x. no more than one mana of each color may be spent this way"];

    // X is paid with one mana each of X different colors.
    public Ir.IrNode Means => new Ir.XManaOnly("Colored", true);
}
