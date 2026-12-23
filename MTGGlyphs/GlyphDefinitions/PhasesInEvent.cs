namespace MTGGlyphs.GlyphDefinitions;

/// <summary>This permanent or another phasing in: "{this} or another spirit you control phases in".</summary>
/// <exampledoc>King of the Oathbreakers</exampledoc>
/// <examplecapture>{this} or another spirit you control phases in</examplecapture>
[Dependent]
public class PhasesInEvent : Glyph
{
    public override Nib[] Nibs => [Prop(Permanents), "phases in"];

    public ThisOrAnother Permanents { get; set; }
}
