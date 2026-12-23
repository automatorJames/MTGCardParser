namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Each of the players told apart by what they have: "each opponent who controls more lands than you".</summary>
/// <exampledoc>Ward of Bones</exampledoc>
/// <examplecapture>each opponent who controls more lands than you</examplecapture>
[Dependent]
public class EachToldApart : Glyph
{
    public override Nib[] Nibs => ["each", Prop(Who)];

    public PlayersToldApart Who { get; set; }
}
