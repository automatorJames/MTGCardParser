namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mangara, the Diplomat, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mangara, the Diplomat</exampledoc>
[Fallback]
public class MangaraTheDiplomatRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks with creatures, if two or more of those creatures are attacking you and/or planeswalkers you control, draw a card"];

    // Attacking you or a planeswalker you control.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            Player(Ir.PlayerKind.AnyOpponent),
            "AttackedWith",
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.InCombatWith(
                            new Ir.Union(
                                [
                                    You,
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Planeswalker], Controller: YouControl))],
                                Ir.Connective.Or),
                            "Attacking")]),
                new Ir.Bound(2, Ir.Comparison.GreaterOrEqual))),
        new Ir.Draw(You, 1));
}
