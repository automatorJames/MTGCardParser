namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Truth or Consequences, held whole with what it means.</summary>
/// <exampledoc>Truth or Consequences</exampledoc>
[WholeLine]
public class TruthOrConsequencesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["secret council — each player secretly votes for ", Nib.This, ", then those votes are revealed. you draw cards equal to the number of truth votes. then choose an opponent at random. ", Nib.This, " deals 3 damage to that player for each consequences vote"];

    // 3 for each consequences vote.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "SecretCouncil",
        new Ir.SpellAbility(
            Steps(
                new Ir.Vote(["truth", "consequences"], true),
                new Ir.Draw(You, new Ir.VoteCount("truth")),
                new Ir.DealDamage(
                    ThisCard,
                    [new(new Ir.Arithmetic(3, "Times", new Ir.VoteCount("consequences")), Player(Ir.PlayerKind.EachOpponent))]))));
}
