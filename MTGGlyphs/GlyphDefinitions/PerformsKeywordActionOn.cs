namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A keyword action a player performs on something: "(its controller) manifests the top card of their library", "cloaks the top card of their library".</summary>
/// <exampledoc>Reality Shift</exampledoc>
/// <examplecapture>manifests the top card of their library</examplecapture>
[Dependent]
[YieldsTo(typeof(PerformsKeywordAction))]
public class PerformsKeywordActionOn : Glyph, IPredicate
{
    public override Nib[] Nibs => [Prop(Action), Prop(Object)];

    public KeywordActionDoneTo Action { get; set; }

    public OneOf<CardActedOn, IndefiniteCardInZone, PermanentPhrase, IndefinitePermanent> Object { get; set; }
}
