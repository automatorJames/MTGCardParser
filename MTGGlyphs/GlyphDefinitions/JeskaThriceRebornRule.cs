namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Jeska, Thrice Reborn, held whole with what it means.</summary>
/// <exampledoc>Jeska, Thrice Reborn</exampledoc>
[Fallback]
public class JeskaThriceRebornRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["jeska enters with a loyalty counter on her for each time you've cast a commander from the command zone this game"];

    // No commanders: the game isn't Commander, so none was cast and she enters with no counter from it.
    public Ir.IrNode Means => Nothing;
}
