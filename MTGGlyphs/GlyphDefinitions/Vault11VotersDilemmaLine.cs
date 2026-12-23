namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vault 11: Voter's Dilemma, held whole with what it means.</summary>
/// <exampledoc>Vault 11: Voter's Dilemma</exampledoc>
[WholeLine]
public class Vault11VotersDilemmaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["ii, iii — each player secretly votes for up to one creature, then those votes are revealed. if no creature got votes, each player draws a card. otherwise, destroy each creature with the most votes or tied for most votes"];

    // Handwritten: a secret vote for up to one creature; no votes, each player draws; otherwise the most-voted creatures are destroyed.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [2, 3],
        Steps(
            new Ir.Vote([], true, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), UpTo: true)),
            new Ir.Conditional(
                new Ir.CountCondition(new Ir.MostVoted(), Ir.Comparison.Equal, 0),
                new Ir.Draw(Player(Ir.PlayerKind.EachPlayer), 1),
                new Ir.Destroy(new Ir.MostVoted()))));
}
