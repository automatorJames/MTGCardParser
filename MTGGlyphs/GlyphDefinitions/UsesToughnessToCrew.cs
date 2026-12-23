namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Toughness counting where power would, for what a creature taps for: "crews vehicles using its toughness rather than its power", "saddles mounts and crews vehicles using …", "stations permanents using …".</summary>
/// <exampledoc>Giant Ox</exampledoc>
/// <examplecapture>crews vehicles using its toughness rather than its power</examplecapture>
[Dependent]
public class UsesToughnessToCrew : Glyph, IPredicate
{
    public override Nib[] Nibs => [Prop(Use), "using its toughness rather than its power"];

    public ToughnessUse Use { get; set; }
}
