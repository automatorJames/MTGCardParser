namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Opal Palace, held whole with what it means.</summary>
/// <exampledoc>Opal Palace</exampledoc>
[Fallback]
public class OpalPalaceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you spend this mana to cast your commander, it enters with a number of additional +1/+1 counters on it equal to the number of times it's been cast from the command zone this game"];

    // Without a commander: read as "{1}, {t}: add one mana of any color in your commander's color identity.".
    public Ir.IrNode Means => Nothing;
}
