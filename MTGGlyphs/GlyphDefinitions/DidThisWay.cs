namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a player did in the effect just described, after "who": "discarded a card this way", "didn't discard a creature card this way", "sacrificed a creature this way", "discarded their hand this way".</summary>
/// <exampledoc>Mog, Moogle Warrior</exampledoc>
/// <examplecapture>discarded a card this way</examplecapture>
[Dependent]
public class DidThisWay : Glyph
{
    public override Nib[] Nibs => [Prop(Negated), Prop(Deed), Prop(What), "this way"];

    [RegexPattern("didn't")]
    public bool Negated { get; set; }

    public DeedThisWay Deed { get; set; }

    public OneOf<TheirHand, IndefiniteCard, IndefinitePermanent> What { get; set; }
}
