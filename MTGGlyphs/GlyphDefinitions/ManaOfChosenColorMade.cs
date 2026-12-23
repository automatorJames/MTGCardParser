namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Mana of the chosen color being made: "a basic land is tapped for mana of the chosen color".</summary>
/// <exampledoc>Gauntlet of Power</exampledoc>
/// <examplecapture>a basic land is tapped for mana of the chosen color</examplecapture>
[Dependent]
public class ManaOfChosenColorMade : Glyph
{
    public override Nib[] Nibs => [Prop(Land), "is tapped for mana of the chosen color"];

    public IndefinitePermanent Land { get; set; }
}
