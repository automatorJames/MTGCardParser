namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gluttonous Hellkite, held whole with what it means.</summary>
/// <exampledoc>Gluttonous Hellkite</exampledoc>
[WholeLine]
public class GluttonousHellkiteLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell, each player sacrifices x creatures. this creature enters with two +1/+1 counters on it for each creature sacrificed this way"];

    // The counters are settled as the trigger resolves.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Cast"]),
        Steps(
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), new Ir.Variable("X"))),
            new Ir.EntersBattlefield(
                ThisCard,
                With: [
                    new Ir.PutCounters(
                        ThisCard,
                        new(
                            "+1/+1",
                            new Ir.Product(
                                2,
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Those,
                                        new([CardType.Creature], [Ir.AffectedThisWay.SacrificedThisWay]))))))])));
}
