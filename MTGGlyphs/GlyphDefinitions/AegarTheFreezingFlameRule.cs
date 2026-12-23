namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Aegar, the Freezing Flame, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Aegar, the Freezing Flame</exampledoc>
[Fallback]
public class AegarTheFreezingFlameRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature or planeswalker an opponent controls is dealt excess damage, if a giant, wizard, or spell you controlled dealt damage to it this turn, draw a card"];

    // Excess damage trigger; the intervening if asks the turn's damage events for a giant, wizard or spell of yours dealing damage to that permanent.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature, CardType.Planeswalker], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#1"),
            ["IsDealtExcessDamage"]),
        new Ir.Conditional(
            new Ir.Happened(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CreatureType.Giant, CreatureType.Wizard, Ir.ObjectKind.Spell], Controller: YouControl)),
                    ["DealtDamage"],
                    Other: new Ir.Reference("#1", "it", "permanent")),
                "ThisTurn"),
            new Ir.Draw(You, 1)));
}
