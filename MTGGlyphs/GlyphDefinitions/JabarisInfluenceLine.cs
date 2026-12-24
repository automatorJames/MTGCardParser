namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jabari's Influence, held whole with what it means.</summary>
/// <exampledoc>Jabari's Influence</exampledoc>
[WholeLine]
public class JabarisInfluenceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of target nonartifact, nonblack creature that attacked you this turn and put a -1/-0 counter on it"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.GainControl(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [CardType.Creature],
                        [Not(CardType.Artifact), Not(ManaColor.Black)],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["AttackedYou"]), "ThisTurn"))]),
                    Binding: "#1")),
            new Ir.PutCounters(new Ir.Reference("#1", "it", "creature"), new("-1/-0", 1))));
}
