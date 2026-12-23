namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What players do in turn, and who starts: "starting with the next opponent in turn order, each opponent chooses …". With two players there is one order to say.</summary>
/// <exampledoc>Manifold Insights</exampledoc>
/// <examplecapture>starting with the next opponent in turn order, each opponent chooses a different nonland card from among them</examplecapture>
public class InTurnOrder : Glyph
{
    public override Nib[] Nibs => ["starting with the next opponent in turn order,", Prop(Effect)];

    public DynamicGlyph Effect { get; set; }
}
