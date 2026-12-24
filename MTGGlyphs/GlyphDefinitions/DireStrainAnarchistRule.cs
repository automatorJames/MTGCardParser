namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Dire-Strain Anarchist, held whole with what it means.</summary>
/// <exampledoc>Dire-Strain Anarchist</exampledoc>
[Fallback]
public class DireStrainAnarchistRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, it deals 2 damage to each of up to one target creature, up to one target player, and/or up to one target planeswalker"];

    // The front face's attack trigger, with 2 damage.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    2,
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 1, true, Binding: "#1"),
                            new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#2", UpTo: true),
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Planeswalker]), 1, true, Binding: "#3")],
                        Ir.Connective.AndOr))]));
}
