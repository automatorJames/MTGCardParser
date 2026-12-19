namespace MTGGlyphs.GlyphDefinitions;

/// <summary>
/// A spell's extra that applies only while its caster controls a commander: "if you control a commander as you cast this
/// spell, you may choose both instead", "if you control a commander, you may cast this spell without paying its mana cost".
/// Outside a Commander game no one controls a commander, so the spell is only what the rest of its text says.
/// </summary>
/// <exampledoc>Jeska's Will</exampledoc>
/// <examplecapture>if you control a commander as you cast this spell, you may choose both instead</examplecapture>
public class CommanderRider : Glyph
{
    public override Nib[] Nibs => [Alt("if you control a commander as you cast this spell, you may choose both instead",
        "if you control a commander, you may cast this spell without paying its mana cost")];
}
