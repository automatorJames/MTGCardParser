namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kookus, held whole with what it means.</summary>
/// <exampledoc>Kookus</exampledoc>
[WholeLine]
public class KookusLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if you don't control a creature named keeper of ", Nib.This, ", this creature deals 3 damage to you and attacks this turn if able"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(new Ir.DealDamage(ThisCard, [new(3, You)]), new Ir.MustCombat(ThisCard, ["Attack"], "ThisTurn")),
        new Ir.Controls(
            You,
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.Named("Keeper of Kookus")])),
            true));
}
