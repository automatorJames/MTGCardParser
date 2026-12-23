namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Conditions on cards, on what a turn has seen and on what an effect came to, beside those of <see cref="StateOfThings"/>.</summary>
/// <exampledoc>Dreadlight Monstrosity</exampledoc>
/// <examplecapture>you own a card in exile</examplecapture>
[Dependent]
public class StateOfAffairs : GlyphOneOf
{
    public ItIsSuchCard ItIsSuchCard { get; set; }
    public ItIsEitherCard ItIsEitherCard { get; set; }
    public CopyIsPermanentSpell CopyIsPermanentSpell { get; set; }
    public SpellTargetsThat SpellTargetsThat { get; set; }
    public AttackingManyOpponents AttackingManyOpponents { get; set; }
    public IsBlockingThis IsBlockingThis { get; set; }
    public CardsAreAbove CardsAreAbove { get; set; }
    public WasDealtDamageBy WasDealtDamageBy { get; set; }
    public SourcesDealtDamage SourcesDealtDamage { get; set; }
    public ThisOrAnotherEntered ThisOrAnotherEntered { get; set; }
    public OwnsCardInExile OwnsCardInExile { get; set; }
    public UndoneByOpponent UndoneByOpponent { get; set; }
    public DealtDamageByMany DealtDamageByMany { get; set; }
    public CardsPutIntoTheirGraveyard CardsPutIntoTheirGraveyard { get; set; }
    public HandSizeEither HandSizeEither { get; set; }
    public HeldSinceYourTurnBegan HeldSinceYourTurnBegan { get; set; }
    public CardsRemainExiled CardsRemainExiled { get; set; }
    public NoMoreCounters NoMoreCounters { get; set; }
    public ThoseHaveTotal ThoseHaveTotal { get; set; }
    public CardsOfDifferent CardsOfDifferent { get; set; }
    public AllRevealedAre AllRevealedAre { get; set; }
    public YouCannot YouCannot { get; set; }
    public InCommandZoneOrBattlefield InCommandZoneOrBattlefield { get; set; }
}
