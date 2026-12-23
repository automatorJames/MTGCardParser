namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Aswan Jaguar, held whole with what it means.</summary>
/// <exampledoc>Aswan Jaguar</exampledoc>
[Fallback]
public class AswanJaguarSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{g}{g}, {t}: bury target creature of the chosen type"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{g}", "{g}"]), new Ir.TapSelf()],
        Steps(
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], With: [new Ir.OfChosen("OfTheChosenType")]),
                    Binding: "#1")),
            new Ir.CantBeRegenerated(new Ir.Reference("#1", "it"))));
}
