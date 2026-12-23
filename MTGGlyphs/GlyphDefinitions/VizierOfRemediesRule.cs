namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Vizier of Remedies, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Vizier of Remedies</exampledoc>
[Fallback]
public class VizierOfRemediesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if one or more -1/-1 counters would be put on a creature you control, that many -1/-1 counters minus one are put on it instead"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                new Ir.PutCounters(new Ir.Reference("#1", "it", "creature"), new("-1/-1", new Ir.Special("OneOrMore")))),
            new Ir.Instead(
                new Ir.PutCounters(
                    new Ir.Reference("#1", "it", "creature"),
                    new("-1/-1", new Ir.Arithmetic(new Ir.Special("ThatMany"), "Minus", 1))))));
}
