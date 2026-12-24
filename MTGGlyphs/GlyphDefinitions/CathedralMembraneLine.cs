namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cathedral Membrane, held whole with what it means.</summary>
/// <exampledoc>Cathedral Membrane</exampledoc>
[WholeLine]
public class CathedralMembraneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies during combat, it deals 6 damage to each creature it blocked this combat"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    6,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new([CardType.Creature], With: [new Ir.InCombatWith(ThisCard, "BlockedBy")])))]),
        new Ir.ItsPhase(new("CombatPhase")));
}
