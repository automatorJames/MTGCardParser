namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Pain's Reward, held whole with what it means.</summary>
/// <exampledoc>Pain's Reward</exampledoc>
[WholeLine]
public class PainsRewardLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may bid life. you start the bidding with a bid of any number. in turn order, each player may top the high bid. the bidding ends if the high bid stands. the high bidder loses life equal to the high bid and draws four cards"];

    // Bid life from any number; the high bidder pays it and draws four.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.BidLife(Binding: "#2"),
            new Ir.LoseLife(new Ir.Reference("#2", "the high bidder"), new Ir.Variable("X")),
            new Ir.Draw(new Ir.Reference("#2", "the high bidder"), 4)));
}
