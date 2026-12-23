namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Freyalise's Winds, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Freyalise's Winds</exampledoc>
[Fallback]
public class FreyalisesWindsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a permanent with a wind counter on it would untap during its controller's untap step, remove all wind counters from it instead"];

    // A permanent with wind counters stays tapped in its controller's untap step and loses its wind counters instead.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], With: [new Ir.WithCounters(new("wind", 1))])),
                new Ir.Untap(
                    new Ir.Reference(null, "it", "permanent"),
                    new Ir.DuringPhase(
                        new(
                            "UntapStep",
                            Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "it", "permanent")))))),
            new Ir.RemoveCounters(new Ir.Reference(null, "it", "permanent"), new("wind", new Ir.Special("All")))));
}
