namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kindred Boon, held whole with what it means.</summary>
/// <exampledoc>Kindred Boon</exampledoc>
[Fallback]
public class KindredBoonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{w}: put a divinity counter on target creature you control of the chosen type"];

    // Divinity counter on target creature you control of the chosen type.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}", "{w}"])],
        new Ir.PutCounters(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], Controller: YouControl, With: [new Ir.OfChosen("OfTheChosenType")]),
                Binding: "#1"),
            new("divinity", 1)));
}
