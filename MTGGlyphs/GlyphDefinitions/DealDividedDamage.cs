namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Damage divided among several recipients: "deals 4 damage divided as you choose among any number of targets", "deals x damage divided evenly, rounded down, among any number of targets", "deals 3 damage divided as you choose among one, two, or three targets", "… among one or two target creatures with flying", "… among up to eight targets", "… among up to x target creatures". The division is announced as the spell is cast.</summary>
/// <exampledoc>Pyrotechnics</exampledoc>
/// <examplecapture>deals 4 damage divided as you choose among any number of targets</examplecapture>
[Dependent]
public class DealDividedDamage : Glyph, IPredicate
{
    public override Nib[] Nibs => [Pattern("deals?"), Prop(Amount), "damage", Prop(Measure), "divided", Prop(Division), "among", Prop(Recipients)];

    [Optional]
    public OneOf<ArithmeticAmount, Quantity?> Amount { get; set; }
    /// <summary>"Damage equal to its power divided as you choose".</summary>
    [Optional]
    public EqualTo Measure { get; set; }
    public DamageDivision Division { get; set; }
    public OneOf<AnyNumberOfRecipients, ChosenNumberOfTargets, CountedAnyTargets, CountedTargets> Recipients { get; set; }
}
