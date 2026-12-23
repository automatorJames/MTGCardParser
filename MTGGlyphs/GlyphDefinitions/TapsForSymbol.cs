namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player tapping a permanent for colorless mana: "you tap a permanent for {c}".</summary>
/// <exampledoc>Forsaken Monument</exampledoc>
/// <examplecapture>you tap a permanent for {c}</examplecapture>
[Dependent]
public class TapsForSymbol : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Pattern("taps?"), Prop(Permanent), "for {c}"];

    public WhichPlayer Player { get; set; }
    public IndefinitePermanent Permanent { get; set; }
}
