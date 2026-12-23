namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What holds in the extra turn just given: "during that turn, damage can't be prevented".</summary>
/// <exampledoc>Kang the Conqueror</exampledoc>
/// <examplecapture>during that turn, power-up abilities can't be activated</examplecapture>
public class DuringThatTurn : Glyph
{
    public override Nib[] Nibs => ["during that turn,", Prop(Effect)];

    public DynamicGlyph Effect { get; set; }
}
