namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Krile Baldesion, held whole with what it means.</summary>
/// <exampledoc>Krile Baldesion</exampledoc>
[Fallback]
public class KrileBaldesionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["trace aether — whenever you cast a noncreature spell, you may return target creature card with mana value equal to that spell's mana value from your graveyard to your hand"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "trace aether",
        new Ir.TriggeredAbility(
            new Ir.SpellCastEvent(
                You,
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [Not(CardType.Creature)]), Binding: "#1")),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.CharacteristicOf(new Ir.Reference("#1", "that spell"), "ManaValue"),
                                    Ir.Comparison.Equal)],
                            Zone: new("Graveyard", You)),
                        Binding: "#2"),
                    new("Hand", You)),
                You)));
}
