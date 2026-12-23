namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Expropriate, held whole with what it means.</summary>
/// <exampledoc>Expropriate</exampledoc>
[WholeLine]
public class ExpropriateLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["council's dilemma — starting with you, each player votes for time or money. for each time vote, take an extra turn after this one. for each money vote, choose a permanent owned by the voter and gain control of it. exile ", Nib.This];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Vote(["time", "money"]),
            new Ir.ForEachOf(new Ir.ExtraTurn(You, true), new Ir.VoteCount("time")),
            new Ir.ForEachOf(
                new Ir.GainControl(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], Controller: new(You, "Own")))),
                new Ir.VoteCount("money", You)),
            new Ir.ForEachOf(
                new Ir.GainControl(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Permanent], Controller: new(Player(Ir.PlayerKind.EachOpponent), "Own")))),
                new Ir.VoteCount("money", Player(Ir.PlayerKind.EachOpponent))),
            new Ir.Exile(ThisCard)));
}
