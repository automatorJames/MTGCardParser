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
}
