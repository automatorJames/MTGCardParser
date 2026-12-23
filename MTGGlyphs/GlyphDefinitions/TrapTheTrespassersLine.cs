namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Trap the Trespassers, held whole with what it means.</summary>
/// <exampledoc>Trap the Trespassers</exampledoc>
[WholeLine]
public class TrapTheTrespassersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["secret council — each player secretly votes for a creature you don't control, then those votes are revealed. for each creature with one or more votes, put that many stun counters on it, then tap it. (if a permanent with a stun counter would become untapped, remove one from it instead"];

    // Handwritten: the secret vote, then each creature with one or more votes gets that many stun counters and is tapped.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "SecretCouncil",
        new Ir.SpellAbility(
            Steps(
                new Ir.Vote(
                    [],
                    true,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: new(You, Negated: true)))),
                new Ir.ForEachOf(
                    Steps(
                        new Ir.PutCounters(
                            new Ir.Reference(null, "it"),
                            new("stun", new Ir.VotesOn(new Ir.Reference(null, "it")))),
                        new Ir.Tap(new Ir.Reference(null, "it"))),
                    new Ir.CountOf(new Ir.MostVoted(true))))));
}
