namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Quakebringer, held whole with what it means.</summary>
/// <exampledoc>Quakebringer</exampledoc>
[WholeLine]
public class QuakebringerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, ", Nib.This, " deals 2 damage to each opponent. this ability triggers only if ", Nib.This, " is on the battlefield or if ", Nib.This, " is in your graveyard and you control a giant"];

    // Triggers on the battlefield, or from your graveyard while you control a Giant.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.DealDamage(ThisCard, [new(2, Player(Ir.PlayerKind.EachOpponent))]),
        new Ir.Or(
            [
                new Ir.IsInZone(ThisCard, new("Battlefield")),
                new Ir.And(
                    [
                        new Ir.IsInZone(ThisCard, new("Graveyard", You)),
                        new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Giant])))])]));
}
