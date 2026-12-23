namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A limit on untapping: "players can't untap more than one artifact during their untap steps".</summary>
/// <exampledoc>Damping Field</exampledoc>
/// <examplecapture>players can't untap more than one artifact during their untap steps</examplecapture>
public class UntapLimit : Glyph
{
    public override Nib[] Nibs => ["players can't untap more than", Prop(Count), Prop(Qualifier), Plural(Prop(Kind)), "during their untap steps"];

    public Quantity Count { get; set; }

    [Optional]
    public TargetQualifier Qualifier { get; set; }

    public PermanentKind Kind { get; set; }
}
