namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Every card revealed being of a kind: "all cards revealed this way are creature cards".</summary>
/// <exampledoc>Game Preserve</exampledoc>
/// <examplecapture>all cards revealed this way are creature cards</examplecapture>
[Dependent]
public class AllRevealedAre : Glyph
{
    public override Nib[] Nibs => ["all cards revealed this way are", Prop(Kind), "cards"];

    public QualifierWords Kind { get; set; }
}
