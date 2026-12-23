namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Omo, Queen of Vesuva, held whole with what it means.</summary>
/// <exampledoc>Omo, Queen of Vesuva</exampledoc>
[Fallback]
public class OmoQueenOfVesuvaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each land with an everything counter on it is every land type in addition to its other types"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.BecomesAspect(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Land], With: [new Ir.WithCounters(new("everything", 1))])),
            [new("EveryLandType", "TypeDesignation")],
            true,
            Verb: "Is"));
}
