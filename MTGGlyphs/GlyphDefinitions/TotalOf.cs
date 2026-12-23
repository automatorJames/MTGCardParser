namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"the total power of creatures you control": a characteristic summed over a group - permanents, or objects named earlier ("the total power of the sacrificed creatures", "the total mana value of those cards", "the total power of the exiled cards"). The frame records "other", excluding this permanent ("the total mana value of other creatures you control"), or cards in a zone ("the total mana value of instant and sorcery cards in your graveyard").</summary>
/// <exampledoc>Ghalta, Primal Hunger</exampledoc>
/// <examplecapture>the total power of creatures you control</examplecapture>
[Dependent]
public class TotalOf : Glyph
{
    public override Nib[] Nibs => ["the total", Prop(Characteristic), "of", Opt("other"), Prop(Group)];

    public Characteristic Characteristic { get; set; }
    public OneOf<Permanents, HandledObject, ThatCardPhrase, ThatCard, CardsInZone, OwnedCardsInZones, AllAffectedThisWay, CardsUsedToCraft, CardsHandledThisTurn> Group { get; set; }
}
