namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A forced attack or block, as a predicate: "attacks each combat if able", "blocks each combat if able", "attacks or blocks each combat if able", "attack this turn if able", "attacks that player this combat if able", or with no period, when something else attacks: "if this creature attacks, all creatures you control attack if able". Replaces the {this}-only AttacksEachCombat.</summary>
/// <exampledoc>Akoum Firebird</exampledoc>
/// <examplecapture>attacks each combat if able</examplecapture>
[Dependent]
public class AttacksIfAble : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Plural(Prop(Action)), Prop(ThatPlayer), Prop(You), Prop(OrBlocks), Prop(Period), "if able", Prop(AnotherPlayer)];

    public CombatAction Action { get; set; }
    /// <summary>"Attacks that player this combat if able": the one opponent, chosen just before (two players).</summary>
    [Optional]
    [RegexPattern("that player")]
    public bool? ThatPlayer { get; set; }
    /// <summary>"Target creature an opponent controls attacks you this turn if able."</summary>
    [RegexPattern("you")]
    public bool You { get; set; }
    [RegexPattern("or blocks?")]
    public bool OrBlocks { get; set; }
    [Optional]
    public CombatPeriod? Period { get; set; }
    // (With two players there is no other to attack.)
    [RegexPattern("and attacks? a player other than you if able")]
    public bool AnotherPlayer { get; set; }
}
