namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Those of the cards just revealed or looked at with something in common: "all of them with that name".</summary>
/// <exampledoc>Desperate Research</exampledoc>
/// <examplecapture>all of them with that name</examplecapture>
[Dependent]
public class AllOfThem : Glyph
{
    public override Nib[] Nibs => ["all of them", Prop(With)];

    public OneOf<WithChosenName, WithQualifier> With { get; set; }
}
