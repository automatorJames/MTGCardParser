namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Infernal Kirin, held whole with what it means.</summary>
/// <exampledoc>Infernal Kirin</exampledoc>
[WholeLine]
public class InfernalKirinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spirit or arcane spell, target player reveals their hand and discards all cards with that spell's mana value"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CreatureType.Spirit, CreatureType.Arcane])]),
                Binding: "#1")),
        Steps(
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#2"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#2", "their"))))),
            new Ir.Discard(
                new Ir.Reference("#2", "that player"),
                new Ir.Special("All"),
                new(
                    [Ir.ObjectKind.Card],
                    With: [
                        new Ir.CharacteristicCompared(
                            "ManaValue",
                            Ir.Comparison.Equal,
                            new Ir.Reference("#1", "that spell"),
                            "ManaValue")]))));
}
