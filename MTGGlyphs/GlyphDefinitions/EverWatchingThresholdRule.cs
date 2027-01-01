namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ever-Watching Threshold, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ever-Watching Threshold</exampledoc>
/// <examplecapture>whenever an opponent attacks, if they attacked you and/or a planeswalker you control, draw a card</examplecapture>
[Fallback]
public class EverWatchingThresholdRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks, if they attacked you and/or a planeswalker you control, draw a card"];

    // Not when they attack a battle alone.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            Player(Ir.PlayerKind.AnyOpponent),
            "AttackedWith",
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    With: [new Ir.InCombatWith(new Ir.Union([You, new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Planeswalker], Controller: YouControl))], Ir.Connective.Or), "Attacking")]),
                new Ir.Special("OneOrMore"))),
        new Ir.Draw(You, 1));
}
