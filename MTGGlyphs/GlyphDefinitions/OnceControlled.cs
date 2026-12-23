namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent by who controlled it, before what happened to it: "a permanent you controlled", "a creature or planeswalker an opponent controlled".</summary>
/// <exampledoc>Demonic Junker</exampledoc>
/// <examplecapture>a creature you controlled</examplecapture>
[Dependent]
public class OnceControlled : Glyph
{
    public override Nib[] Nibs => [Pattern("an?"), Prop(Kind), Prop(Controller), "controlled"];

    public OneOf<ManyOf<PermanentKind>, PermanentKind> Kind { get; set; }

    public WhichPlayer Controller { get; set; }
}
