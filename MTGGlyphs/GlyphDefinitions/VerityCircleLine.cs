namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Verity Circle, held whole with what it means.</summary>
/// <exampledoc>Verity Circle</exampledoc>
[WholeLine]
public class VerityCircleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature an opponent controls becomes tapped, if it isn't being declared as an attacker, you may draw a card"];

    // 'being declared as an attacker' as not attacking.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#1"),
            ["BecomesTapped"]),
        new Ir.Optional(new Ir.Draw(You, 1), You),
        new Ir.ObjectIs(new Ir.Reference("#1", "it", "creature"), [CombatState.Attacking], true, "Is"));
}
