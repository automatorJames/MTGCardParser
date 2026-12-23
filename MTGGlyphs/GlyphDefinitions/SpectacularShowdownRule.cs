namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Spectacular Showdown, held whole with what it means.</summary>
/// <exampledoc>Spectacular Showdown</exampledoc>
[Fallback]
public class SpectacularShowdownRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put a double strike counter on target creature, then goad each creature that had a double strike counter put on it this way"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PutCounters(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature])), new("double strike", 1)),
            new Ir.KeywordAction([new("Goad")], Objects: new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature])))));
}
