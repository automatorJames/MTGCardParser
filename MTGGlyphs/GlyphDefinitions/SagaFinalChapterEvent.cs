namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A saga's last chapter, as a trigger condition: "the final chapter ability of a saga you control triggers", "… resolves".</summary>
/// <exampledoc>Historian's Boon</exampledoc>
/// <examplecapture>the final chapter ability of a saga you control triggers</examplecapture>
[Dependent]
public class SagaFinalChapterEvent : Glyph
{
    public override Nib[] Nibs => ["the final chapter ability of a saga you control", Prop(Moment)];

    public ChapterMoment Moment { get; set; }
}
