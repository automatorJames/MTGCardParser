namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Donna Noble, held whole with what it means.</summary>
/// <exampledoc>Donna Noble</exampledoc>
[Fallback]
public class DonnaNobleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " or a creature it's paired with is dealt damage, ", Nib.This, " deals that much damage to target opponent"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent(
            [
                new Ir.ObjectEvent(ThisCard, ["IsDealtDamage"]),
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            With: [new Ir.Satisfying(new Ir.IsPaired(new Ir.Reference(null, "it"), ThisCard))]),
                        Binding: "#1"),
                    ["IsDealtDamage"])]),
        new Ir.DealDamage(ThisCard, [new(new Ir.Special("ThatMuch"), Player(Ir.PlayerKind.TargetOpponent))]));
}
