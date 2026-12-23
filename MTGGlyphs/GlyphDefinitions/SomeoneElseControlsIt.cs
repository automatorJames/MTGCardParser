namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"A player other than this creature's owner controls it".</summary>
/// <exampledoc>Bronze Bombshell</exampledoc>
/// <examplecapture>a player other than this creature's owner controls it</examplecapture>
[Dependent]
public class SomeoneElseControlsIt : Glyph
{
    public override Nib[] Nibs => ["a player other than", Prop(Permanent), "'s owner controls it"];

    public ThisCreature Permanent { get; set; }
}
