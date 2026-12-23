namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What an object named earlier isn't or wasn't: "it's not a token", "it's not a vehicle", "the discarded card wasn't a land card".</summary>
/// <exampledoc>Brass's Tunnel-Grinder</exampledoc>
/// <examplecapture>it's not a vehicle</examplecapture>
[Dependent]
public class IsNotOfKind : Glyph
{
    public override Nib[] Nibs => [Prop(Object), Prop(Kind)];

    public OneOf<ItIsNot, ObjectIsNot> Object { get; set; }
    public OneOf<ArticleKind, IndefiniteCard> Kind { get; set; }
}
