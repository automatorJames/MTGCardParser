namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rasputin Dreamweaver, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rasputin Dreamweaver</exampledoc>
[Fallback]
public class RasputinDreamweaverRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["rasputin can't have more than seven dream counters on it"];

    // At most seven dream counters.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.CounterCap("dream", ThisCard, 7));
}
