namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"A land's ability causes you to add one or more mana of the chosen color".</summary>
/// <exampledoc>Caged Sun</exampledoc>
/// <examplecapture>a land's ability causes you to add one or more mana of the chosen color</examplecapture>
[Dependent]
public class AbilityMakesChosenMana : Glyph
{
    public override Nib[] Nibs => [Prop(Land), "'s ability causes you to add one or more mana of the chosen color"];

    public IndefinitePermanent Land { get; set; }
}
