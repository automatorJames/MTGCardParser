namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"A +1/+1 counter on it", as something it has or doesn't have.</summary>
/// <exampledoc>Coiling Stalker</exampledoc>
/// <examplecapture>a +1/+1 counter on it</examplecapture>
[Dependent]
public class CountersOnItself : Glyph
{
    public override Nib[] Nibs => [Prop(Counters), "on", Alt("it", "them")];

    public Counters Counters { get; set; }
}
