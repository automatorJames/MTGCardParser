namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Toralf, God of Fury // Toralf's Hammer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Toralf, God of Fury // Toralf's Hammer</exampledoc>
[Fallback]
public class ToralfGodOfFuryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature or planeswalker an opponent controls is dealt excess noncombat damage, toralf deals damage equal to the excess to any target other than that permanent"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature, CardType.Planeswalker], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#1"),
            ["IsDealtExcessNoncombatDamage"]),
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.AmountThisWay("ExcessDamage"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [Ir.ObjectKind.Any],
                            With: [new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "that permanent", "permanent"))]),
                        Binding: "#2"))]));
}
