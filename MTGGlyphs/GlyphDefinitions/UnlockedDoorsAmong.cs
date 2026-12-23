namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Doors that are unlocked, among rooms: "unlocked doors among rooms you control".</summary>
/// <exampledoc>Misty Salon</exampledoc>
/// <examplecapture>unlocked doors among rooms you control</examplecapture>
[Dependent]
public class UnlockedDoorsAmong : Glyph
{
    public override Nib[] Nibs => [Pattern("unlocked doors?"), "among", Prop(Rooms)];

    public Permanents Rooms { get; set; }
}
