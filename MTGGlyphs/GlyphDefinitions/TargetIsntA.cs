namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A target excluded by what it is: "that isn't a dinosaur" ("any target that isn't a dinosaur"); a player is never one.</summary>
/// <exampledoc>Wrathful Raptors</exampledoc>
/// <examplecapture>that isn't a dinosaur</examplecapture>
[Dependent]
public class TargetIsntA : Glyph
{
    public override Nib[] Nibs => [Pattern("that (?:isn't|is not)"), Pattern("an?"), Prop(Aspect)];

    public CardAspect Aspect { get; set; }
}
