namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What was attached to a permanent that is gone: "all equipment that were attached to it", "all auras and equipment that were attached to it".</summary>
/// <exampledoc>Murderous Spoils</exampledoc>
/// <examplecapture>all equipment that were attached to it</examplecapture>
[Dependent]
public class ThatWereAttached : Glyph
{
    public override Nib[] Nibs => ["all", Prop(Kinds), "that were attached to", Prop(Host)];

    public OneOf<ManyOf<PluralKind>, PluralKind> Kinds { get; set; }

    public OneOf<It, ThatCard> Host { get; set; }
}
