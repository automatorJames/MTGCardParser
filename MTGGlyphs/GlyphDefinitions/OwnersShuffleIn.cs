namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards of several players each shuffled into its owner's library: "their owners shuffle those cards into their libraries", "the owners of those cards shuffle them into their libraries".</summary>
/// <exampledoc>Turn the Earth</exampledoc>
/// <examplecapture>the owners of those cards shuffle them into their libraries</examplecapture>
public class OwnersShuffleIn : Glyph
{
    public override Nib[] Nibs => [Alt("their owners", "the owners of those cards"), "shuffle", Prop(Cards), "into their libraries"];

    public OneOf<Them, ThatCardPhrase> Cards { get; set; }
}
