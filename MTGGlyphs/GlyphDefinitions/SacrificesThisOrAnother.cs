namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player sacrificing this permanent or another of its kind: "you sacrifice kingpin or another creature".</summary>
/// <exampledoc>Kingpin, Wilson Fisk</exampledoc>
/// <examplecapture>you sacrifice kingpin or another creature</examplecapture>
[Dependent]
public class SacrificesThisOrAnother : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Pattern("sacrifices?"), Prop(Sacrificed)];

    public WhichPlayer Player { get; set; }
    public ThisOrAnother Sacrificed { get; set; }
}
