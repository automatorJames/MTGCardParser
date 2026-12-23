namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a permanent does when something targets it, as an event beside another: "becomes the target of a spell or ability an opponent controls" (<see cref="BecomesTargetTrigger"/> is the trigger on that alone).</summary>
/// <exampledoc>Tectonic Giant</exampledoc>
/// <examplecapture>becomes the target of a spell an opponent controls</examplecapture>
[Dependent]
public class BecomesTargetOf : Glyph
{
    public override Nib[] Nibs => [Pattern("becomes?"), "the target of", Prop(Source), Prop(Controller)];

    public TargetingSource Source { get; set; }

    [Optional]
    public ControlledBy Controller { get; set; }
}
