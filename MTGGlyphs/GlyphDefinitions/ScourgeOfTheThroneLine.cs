namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Scourge of the Throne, held whole with what it means.</summary>
/// <exampledoc>Scourge of the Throne</exampledoc>
[WholeLine]
public class ScourgeOfTheThroneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks for the first time each turn, if it's attacking the player with the most life or tied for most life, untap all attacking creatures. after this phase, there is an additional combat phase"];

    // The player with the most life, as dethrone reads it with two players.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["AttacksAPlayer"], Only: "FirstTimeEachTurn"),
        Steps(
            new Ir.Untap(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CombatState.Attacking]))),
            new Ir.AdditionalPhase("CombatPhase", "AfterThisPhase", "One")),
        new Ir.CompareCount(
            new Ir.LifeTotal(Player(Ir.PlayerKind.DefendingPlayer)),
            Ir.Comparison.GreaterOrEqual,
            new Ir.LifeTotal(You)));
}
