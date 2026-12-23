namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sword of Hours, held whole with what it means.</summary>
/// <exampledoc>Sword of Hours</exampledoc>
[WholeLine]
public class SwordOfHoursLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever equipped creature deals combat damage, roll a d12. if the result is greater than the damage dealt or the result is 12, double the number of +1/+1 counters on that creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
            ["DealsCombatDamage"]),
        new Ir.LetVariable(
            Steps(
                new Ir.RollDice(You, 1, 12),
                new Ir.Conditional(
                    new Ir.Or(
                        [
                            new Ir.CompareCount(new Ir.Special("LastDieRoll"), Ir.Comparison.Greater, new Ir.Variable("X")),
                            new Ir.CompareCount(new Ir.Special("LastDieRoll"), Ir.Comparison.Equal, 12)]),
                    new Ir.DoubleCounters("+1/+1", new Ir.Reference("#1", "that creature")))),
            "X",
            new Ir.Special("ThatMuch")));
}
