namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Study Hall, held whole with what it means.</summary>
/// <exampledoc>Study Hall</exampledoc>
[Fallback]
public class StudyHallRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you spend this mana to cast your commander, scry x, where x is the number of times it's been cast from the command zone this game"];

    // Without a commander: read as "{1}, {t}: add one mana of any color.".
    public Ir.IrNode Means => Nothing;
}
