namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Judgment of Alexander, held whole with what it means.</summary>
/// <exampledoc>Judgment of Alexander</exampledoc>
[Fallback]
public class JudgmentOfAlexanderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever damage from a creature is prevented this way, each commander creature you control deals damage equal to its power to that creature"];

    // Without a commander: read as "prevent all damage that would be dealt to you this turn by sources your opponents control.".
    public Ir.IrNode Means => Nothing;
}
