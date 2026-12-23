namespace MTGGlyphs.GlyphDefinitions;

/// <summary>This permanent or another of its kind having entered: "this artifact or another artifact entered the battlefield under your control this turn".</summary>
/// <exampledoc>Master's Manufactory</exampledoc>
/// <examplecapture>this artifact or another artifact entered the battlefield under your control this turn</examplecapture>
[Dependent]
public class ThisOrAnotherEntered : Glyph
{
    public override Nib[] Nibs => [Prop(Which), "entered the battlefield under your control", Prop(Turn)];

    public ThisOrAnother Which { get; set; }

    public TurnSpan Turn { get; set; }
}
