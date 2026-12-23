namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tomik, Wielder of Law, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tomik, Wielder of Law</exampledoc>
[Fallback]
public class TomikWielderOfLawRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks with creatures, if two or more of those creatures are attacking you and/or planeswalkers you control, that opponent loses 3 life and you draw a card"];

    // Two or more attackers at you or your planeswalkers: that opponent loses 3, you draw.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            Player(Ir.PlayerKind.AnyOpponent),
            "AttackedWith",
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.InCombatWith(
                            new Ir.Union(
                                [
                                    You,
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Planeswalker], Controller: YouControl))],
                                Ir.Connective.AndOr),
                            "Attacking")]),
                new Ir.Bound(2, Ir.Comparison.GreaterOrEqual))),
        Steps(new Ir.LoseLife(Player(Ir.PlayerKind.ThatPlayer), 3), new Ir.Draw(You, 1)));
}
