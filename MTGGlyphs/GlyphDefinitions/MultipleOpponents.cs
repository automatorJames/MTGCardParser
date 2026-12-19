namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"you have two or more opponents": a multiplayer game state, as the condition of the Battlebond lands' "this land enters tapped unless you have two or more opponents". In a two-player game it never holds.</summary>
/// <exampledoc>Bountiful Promenade</exampledoc>
/// <examplecapture>you have two or more opponents</examplecapture>
[Dependent]
public class MultipleOpponents : Glyph
{
    public override Nib[] Nibs => ["you have two or more opponents"];
}
