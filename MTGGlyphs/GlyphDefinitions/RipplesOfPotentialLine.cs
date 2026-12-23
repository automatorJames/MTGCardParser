namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ripples of Potential, held whole with what it means.</summary>
/// <exampledoc>Ripples of Potential</exampledoc>
[WholeLine]
public class RipplesOfPotentialLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["proliferate, then choose any number of permanents you control that had a counter put on them this way. those permanents phase out. (to proliferate, choose any number of permanents and/or players, then give each another counter of each kind already there. treat phased-out permanents and anything attached to them as though they don't exist until their controller's next turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.KeywordAction([new("Proliferate")]),
            new Ir.Phasing(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [CardType.Permanent],
                        Controller: YouControl,
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))]),
                    new Ir.Special("AnyNumber")),
                "Out")));
}
