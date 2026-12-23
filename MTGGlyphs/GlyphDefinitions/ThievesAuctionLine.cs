namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Thieves' Auction, held whole with what it means.</summary>
/// <exampledoc>Thieves' Auction</exampledoc>
[WholeLine]
public class ThievesAuctionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile all nontoken permanents. starting with you, each player chooses one of the exiled cards and puts it onto the battlefield tapped under their control. repeat this process until all cards exiled this way have been chosen"];

    // Exile all nontoken permanents; players take turns choosing one of the exiled cards and putting it onto the battlefield tapped under their control until all are chosen.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Conditional(
                new Ir.Not(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [FromAmongCards.AmongExiledWithThis])))),
                new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent], [Not(TokenWord.Token)])))),
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [FromAmongCards.AmongExiledWithThis])),
                    new("Battlefield"),
                    true)),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [FromAmongCards.AmongExiledWithThis]))),
                new Ir.Repeat())));
}
