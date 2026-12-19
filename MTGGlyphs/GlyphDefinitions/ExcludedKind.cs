namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A type a choice of type excludes: "other than wall", "other than creature or land", or a color a choice of color excludes: "other than black" (the Gates and the Thriving lands).</summary>
/// <exampledoc>Standardize</exampledoc>
/// <examplecapture>other than wall</examplecapture>
[Dependent]
public class ExcludedKind : Glyph
{
    public override Nib[] Nibs => ["other than", Prop(Kinds)];

    public OneOf<ManyOf<PermanentKind>, PermanentKind, ManaColor?> Kinds { get; set; }
}
