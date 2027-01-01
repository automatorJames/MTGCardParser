namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Truth or Tale, held whole with what it means.</summary>
/// <exampledoc>Truth or Tale</exampledoc>
[WholeLine]
public class TruthOrTaleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top five cards of your library and separate them into two piles. an opponent chooses one of those piles. put a card from the chosen pile into your hand, then put all other cards revealed this way on the bottom of your library in any order"];

    // Reveal top 5, separate into 2 piles, opponent chooses a pile, put a card from chosen pile into hand and rest on bottom of library.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    5,
                    Binding: "#rev")),
            new Ir.SeparateIntoPiles(new Ir.Reference("#rev", "those cards"), 2, By: You),
            new Ir.ChooseCards(
                You,
                1,
                new([Ir.ObjectKind.Card]),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.AnyOpponent))]),
                    1)),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.RevealedThisWay, Ir.Distinction.Other])),
                new("Library", You, "Bottom", "AnyOrder"))));
}
