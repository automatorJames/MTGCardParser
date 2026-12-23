namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hama Pashar, Ruin Seeker, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hama Pashar, Ruin Seeker</exampledoc>
[Fallback]
public class HamaPasharRuinSeekerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["room abilities of dungeons you own trigger an additional time"];

    // Room abilities of dungeons you own trigger an additional time.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.AdditionalTriggers(null, "DungeonRoom", null));
}
