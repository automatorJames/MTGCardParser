namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"You create or sacrifice a token".</summary>
/// <exampledoc>Mirkwood Bats</exampledoc>
/// <examplecapture>you create or sacrifice a token</examplecapture>
[Dependent]
public class CreatesOrSacrifices : Glyph
{
    public override Nib[] Nibs => ["you create or sacrifice", Prop(Token)];

    public IndefinitePermanent Token { get; set; }
}
