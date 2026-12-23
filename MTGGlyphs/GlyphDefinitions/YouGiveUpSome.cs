namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Your sacrificing some of what you were offered to: "you sacrifice one or more artifacts".</summary>
/// <exampledoc>Ravenous Rotbelly</exampledoc>
/// <examplecapture>you sacrifice one or more zombies</examplecapture>
[Dependent]
public class YouGiveUpSome : Glyph
{
    public override Nib[] Nibs => ["you sacrifice one or more", Prop(What)];

    public PluralKind What { get; set; }
}
