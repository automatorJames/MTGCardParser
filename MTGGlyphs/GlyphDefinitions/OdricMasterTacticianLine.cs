namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Odric, Master Tactician, held whole with what it means.</summary>
/// <exampledoc>Odric, Master Tactician</exampledoc>
[WholeLine]
public class OdricMasterTacticianLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever odric and at least three other creatures attack, you choose which creatures block this combat and how those creatures block"];

    // You declare the blocks this combat.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.ChooseBlocks(You, new Ir.ThisTurn("Combat")),
        new Ir.CountCondition(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CombatState.Attacking]), Other: true),
            Ir.Comparison.GreaterOrEqual,
            3));
}
