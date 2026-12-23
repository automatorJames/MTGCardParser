namespace MTGGlyphs.GlyphDefinitions;

/// <summary>This permanent turning into this face, or something else as well: "this creature enters or transforms into {this}", "this creature transforms into {this} or dies".</summary>
/// <exampledoc>Blightsower Thallid</exampledoc>
/// <examplecapture>this creature transforms into {this} or dies</examplecapture>
[Dependent]
public class BecomesThisFace : Glyph
{
    public override Nib[] Nibs => [Prop(Permanent), Prop(EntersOr), "transforms into", Nib.This, Prop(OrDies)];

    public ThisCreature Permanent { get; set; }
    [RegexPattern("enters or")]
    public bool EntersOr { get; set; }
    [RegexPattern("or dies")]
    public bool OrDies { get; set; }
}
