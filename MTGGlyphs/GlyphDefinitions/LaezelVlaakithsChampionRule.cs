namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Lae'zel, Vlaakith's Champion, held whole with what it means.</summary>
/// <exampledoc>Lae'zel, Vlaakith's Champion</exampledoc>
[Fallback]
public class LaezelVlaakithsChampionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would put one or more counters on a creature or planeswalker you control or on yourself, put that many plus one of each of those kinds of counters on that permanent or player instead"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                You,
                new Ir.PutCounters(
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([CardType.Creature, CardType.Planeswalker], Controller: YouControl)),
                            You],
                        Ir.Connective.Or),
                    new(null, 1, Bound: "OrMore"))),
            new Ir.Instead(new Ir.PutCounters(null, new(null, new Ir.Arithmetic(new Ir.Special("ThatMany"), "Plus", 1))))));
}
