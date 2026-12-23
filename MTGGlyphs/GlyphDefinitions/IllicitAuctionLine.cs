namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Illicit Auction, held whole with what it means.</summary>
/// <exampledoc>Illicit Auction</exampledoc>
[WholeLine]
public class IllicitAuctionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may bid life for control of target creature. you start the bidding with a bid of 0. in turn order, each player may top the high bid. the bidding ends if the high bid stands. the high bidder loses life equal to the high bid and gains control of the creature. (this effect lasts indefinitely"];

    // Bid life from 0; the high bidder pays it and gains control of the creature.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.BidLife(0, Binding: "#2"),
            new Ir.LoseLife(new Ir.Reference("#2", "the high bidder"), new Ir.Variable("X")),
            new Ir.GainControl(
                new Ir.Reference("#2", "the high bidder"),
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"))));
}
