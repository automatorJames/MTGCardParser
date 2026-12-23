namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What you put somewhere by the effect just described: "you put an artifact card into your hand this way", "you put a cave onto the battlefield this way", "you return a nonland card to your hand this way".</summary>
/// <exampledoc>Glimpse the Core</exampledoc>
/// <examplecapture>you put a cave onto the battlefield this way</examplecapture>
[Dependent]
public class YouPutThisWay : Glyph
{
    public override Nib[] Nibs => ["you", Pattern("(?:put|return|returned)"), Prop(What), Prop(To), "this way"];

    public OneOf<IndefinitePermanent, NarrowedCard, IndefiniteCard> What { get; set; }
    public PutPlace To { get; set; }
}
