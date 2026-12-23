namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Volo, Itinerant Scholar, held whole with what it means.</summary>
/// <exampledoc>Volo, Itinerant Scholar</exampledoc>
[Fallback]
public class VoloItinerantScholarSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}: draw a card for each creature type noted for target permanent you control named volo's journal"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.TapSelf()],
        new Ir.Draw(
            You,
            new Ir.CreatureTypesNoted(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Permanent], Controller: YouControl, With: [new Ir.Named("Volo's Journal")]),
                    Binding: "#1"))));
}
