namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How things are with one object or player, as a condition beside those of <see cref="GameState"/>.</summary>
/// <exampledoc>Yennett, Cryptic Sovereign</exampledoc>
/// <examplecapture>its mana value is odd</examplecapture>
[Dependent]
public class StateOfThings : GlyphOneOf
{
    public EnteredUnderYourControl Entered { get; set; }

    public CharacteristicIs CharacteristicIs { get; set; }

    public IsAttackingPlayer IsAttackingPlayer { get; set; }

    public CardsWereExiledWith CardsWereExiledWith { get; set; }

    public HasntDealtDamage HasntDealtDamage { get; set; }

    public OpponentProtects OpponentProtects { get; set; }

    public IsInEitherPlace IsInEitherPlace { get; set; }

    public IsOnTheStack IsOnTheStack { get; set; }

    public HasCountersOfParity HasCountersOfParity { get; set; }

    public WasCastAtAll WasCastAtAll { get; set; }

    public WasAllColors WasAllColors { get; set; }

    public ControlledAsCast ControlledAsCast { get; set; }

    public ControlsBothNamed ControlsBothNamed { get; set; }

    public AmountBeyondAnother AmountBeyondAnother { get; set; }

    public HadMoreThan HadMoreThan { get; set; }

    public FewerDoneThisWay FewerDoneThisWay { get; set; }

    public CountedThisWay CountedThisWay { get; set; }

    public EnteredOrCastFrom EnteredOrCastFrom { get; set; }

    public HasntPlayedIt HasntPlayedIt { get; set; }

    public IsNthSpell IsNthSpell { get; set; }

    public ManaNotSpent ManaNotSpent { get; set; }

    public CharacteristicAgainst CharacteristicAgainst { get; set; }

    public ControlsManyMore ControlsManyMore { get; set; }

    public IsOnTheBattlefield IsOnTheBattlefield { get; set; }

    public ExcessDamageDealtTo ExcessDamageDealtTo { get; set; }

    public TurnDeedDone TurnDeedDone { get; set; }

    public CounterPutOnYours CounterPutOnYours { get; set; }

    public DealsDamageToYouThisWay DealsDamageToYouThisWay { get; set; }

    public CardsInAllGraveyards CardsInAllGraveyards { get; set; }

    public InGraveyardUnder InGraveyardUnder { get; set; }

    public IsOnlySuchCard IsOnlySuchCard { get; set; }

    public CountedAsCast CountedAsCast { get; set; }

    public ControlsWhole ControlsWhole { get; set; }

    public PutCountersThisTurn PutCountersThisTurn { get; set; }

    public HasDealtDamage HasDealtDamage { get; set; }

    public WasCastUsing WasCastUsing { get; set; }

    public TopCardIsColor TopCardIsColor { get; set; }

    public ItIsOfChosenType ItIsOfChosenType { get; set; }

    public AnotherIsAttached AnotherIsAttached { get; set; }

    public WasAttachedToIt WasAttachedToIt { get; set; }

    public NotDeclaredAttacking NotDeclaredAttacking { get; set; }

    public YouReturnedMany YouReturnedMany { get; set; }

    public ThisWayResult ThisWayResult { get; set; }

    public HasMostLife HasMostLife { get; set; }
    public StateOfAffairs StateOfAffairs { get; set; }
    public TwoKindsThere TwoKindsThere { get; set; }
}
