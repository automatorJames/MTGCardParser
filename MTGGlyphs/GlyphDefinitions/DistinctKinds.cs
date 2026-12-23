namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A count of distinct kinds rather than of objects: "basic land types among lands you control" (domain), "colors of mana spent to cast this spell" (converge), "card types among cards in your graveyard" (delirium-style counts), "different mana values among cards in your graveyard", "color among other artifacts you control".</summary>
/// <exampledoc>Exotic Disease</exampledoc>
/// <examplecapture>basic land types among lands you control</examplecapture>
[Dependent]
public class DistinctKinds : Glyph
{
    public override Nib[] Nibs => [Prop(Aspect), Alt("among", "of", "on"), Prop(Among)];

    public CountedAspect Aspect { get; set; }
    public OneOf<CardsInZone, Permanents, OtherPermanents, ManaSpentToCast, ThatCard, ThatCardPhrase, CardsUsedToCraft, CardsHandledThisTurn, AffectedThisWay, It, TargetedObject> Among { get; set; }
}
