namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mages' Contest, held whole with what it means.</summary>
/// <exampledoc>Mages' Contest</exampledoc>
[WholeLine]
public class MagesContestLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you and target spell's controller bid life. you start the bidding with a bid of 1. in turn order, each player may top the high bid. the bidding ends if the high bid stands. the high bidder loses life equal to the high bid. if you win the bidding, counter that spell"];

    // You and its controller bid life from 1; the high bidder pays it; if you win, counter the spell.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.BidLife(1, new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "target spell")), "#2"),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.CounterSpell(new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1"))),
            new Ir.LoseLife(new Ir.Reference("#2", "the high bidder"), new Ir.Variable("X"))));
}
