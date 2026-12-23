namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature exploring a card of one kind: "a creature you control explores a land card".</summary>
/// <exampledoc>Nicanzil, Current Conductor</exampledoc>
/// <examplecapture>a creature you control explores a land card</examplecapture>
[Dependent]
public class ExploresCard : Glyph
{
    public override Nib[] Nibs => [Prop(Explorer), "explores a", Alt("land card", "nonland card")];

    public IndefinitePermanent Explorer { get; set; }
}
