namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Torment of Hailfire, held whole with what it means.</summary>
/// <exampledoc>Torment of Hailfire</exampledoc>
[WholeLine]
public class TormentOfHailfireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["repeat the following process x times. each opponent loses 3 life unless that player sacrifices a nonland permanent of their choice or discards a card"];

    // 'repeat x times' as ForEachOf.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ForEachOf(
            new Ir.UnlessPaid(
                new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), 3),
                new(
                    new Ir.CostChoice(
                        [
                            new Ir.ActionCost(
                                new Ir.Sacrifice(
                                    Player(Ir.PlayerKind.ThatPlayer),
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Any,
                                        new(
                                            [CardType.Permanent],
                                            [Not(CardType.Land)],
                                            With: [new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer))])))),
                            // (The payer discards: "you", the player paying.)
                            new Ir.ActionCost(new Ir.Discard(You, 1))]),
                    Player(Ir.PlayerKind.ThatPlayer))),
            new Ir.Variable("X")));
}
