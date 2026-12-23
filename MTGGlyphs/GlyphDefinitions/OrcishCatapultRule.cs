namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Orcish Catapult, held whole with what it means.</summary>
/// <exampledoc>Orcish Catapult</exampledoc>
[Fallback]
public class OrcishCatapultRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["randomly distribute x -0/-1 counters among a random number of random target creatures"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DistributeCounters(
            new("-0/-1", new Ir.Variable("X")),
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], [Ir.Manner.AtRandom, new("RandomNumber", Vocabulary: "Manner")]),
                new Ir.Special("AnyNumber"),
                Binding: "#1"),
            "AtRandom",
            true));
}
