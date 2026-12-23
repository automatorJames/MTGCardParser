namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kassandra, Eagle Bearer, held whole with what it means.</summary>
/// <exampledoc>Kassandra, Eagle Bearer</exampledoc>
[Fallback]
public class KassandraEagleBearerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control with a legendary equipment attached to it deals combat damage to a player, draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    Controller: YouControl,
                    With: [
                        new Ir.Related(
                            Ir.Relation.HostOf,
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Equipment], [Supertype.Legendary])))]),
                Binding: "#1"),
            ["DealsCombatDamageToAPlayer"]),
        new Ir.Draw(You, 1));
}
