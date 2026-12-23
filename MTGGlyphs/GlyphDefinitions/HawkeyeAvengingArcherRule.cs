namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Hawkeye, Avenging Archer, held whole with what it means.</summary>
/// <exampledoc>Hawkeye, Avenging Archer</exampledoc>
[Fallback]
public class HawkeyeAvengingArcherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature an opponent controls dies, if hawkeye dealt damage to it this turn, draw a card"];

    // Sengir Vampire's dealt-damage-by-this trigger, for an opponent's creature.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    [Ir.DamageHistory.DealtDamageThisTurn],
                    new(Player(Ir.PlayerKind.AnyOpponent)),
                    [new Ir.Related(Ir.Relation.DealtDamageBy, ThisCard)]),
                Binding: "#2"),
            ["Dies"]),
        new Ir.Draw(You, 1));
}
