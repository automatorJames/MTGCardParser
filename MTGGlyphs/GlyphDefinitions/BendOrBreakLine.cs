namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bend or Break, held whole with what it means.</summary>
/// <exampledoc>Bend or Break</exampledoc>
[WholeLine]
public class BendOrBreakLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player separates all nontoken lands they control into two piles. for each player, one of their piles is chosen by one of their opponents of their choice. destroy all lands in the chosen piles. tap all lands in the other piles"];

    // You separate yours and the opponent picks the pile destroyed; then the opponent separates theirs and you pick. The other piles are tapped.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SeparateIntoPiles(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], [Not(TokenWord.Token)], YouControl)),
                2,
                By: You),
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.EachOpponent))]),
                    1)),
            new Ir.Tap(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([CardType.Land]))),
            new Ir.SeparateIntoPiles(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Land], [Not(TokenWord.Token)], new(Player(Ir.PlayerKind.EachOpponent)))),
                2,
                By: Player(Ir.PlayerKind.EachOpponent)),
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(You)]), 1)),
            new Ir.Tap(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([CardType.Land])))));
}
