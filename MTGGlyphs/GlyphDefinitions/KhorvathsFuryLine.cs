namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Khorvath's Fury, held whole with what it means.</summary>
/// <exampledoc>Khorvath's Fury</exampledoc>
[WholeLine]
public class KhorvathsFuryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each player, choose friend or foe. each friend discards all cards from their hand, then draws that many cards plus one. ", Nib.This, " deals damage to each foe equal to the number of cards in their hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChoiceOf(
                [
                    new Ir.LetVariable(
                        Steps(
                            new Ir.Discard(You, new Ir.Special("All")),
                            new Ir.Draw(You, new Ir.Arithmetic(new Ir.Variable("X"), "Plus", 1))),
                        "X",
                        new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))))),
                    new Ir.DealDamage(
                        ThisCard,
                        [
                            new(
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                                You)])]),
            new Ir.ChoiceOf(
                [
                    new Ir.LetVariable(
                        Steps(
                            new Ir.Discard(Player(Ir.PlayerKind.EachOpponent), new Ir.Special("All")),
                            new Ir.Draw(Player(Ir.PlayerKind.EachOpponent), new Ir.Arithmetic(new Ir.Variable("X"), "Plus", 1))),
                        "X",
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.EachOpponent)))))),
                    new Ir.DealDamage(
                        ThisCard,
                        [
                            new(
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.EachOpponent))))),
                                Player(Ir.PlayerKind.EachOpponent))])])));
}
