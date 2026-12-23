namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"You draw your first or second card each turn".</summary>
/// <exampledoc>Lady Octopus, Inspired Inventor</exampledoc>
/// <examplecapture>you draw your first or second card each turn</examplecapture>
[Dependent]
public class DrawsFirstOrSecondCard : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Pattern("draws? (?:your|their) first or second card each turn")];

    public WhichPlayer Player { get; set; }
}
