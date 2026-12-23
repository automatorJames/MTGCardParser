namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tekuthal, Inquiry Dominus, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tekuthal, Inquiry Dominus</exampledoc>
[Fallback]
public class TekuthalInquiryDominusRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{u/p}{u/p}, remove three counters from among other artifacts, creatures, and planeswalkers you control: put an indestructible counter on tekuthal"];

    // 'from among' as removal over the whole group.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{1}", "{u/p}", "{u/p}"]),
            new Ir.ActionCost(
                new Ir.RemoveCounters(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Artifact, CardType.Creature, CardType.Planeswalker], Controller: YouControl),
                        Other: true),
                    new(null, 3)))],
        new Ir.PutCounters(ThisCard, new("indestructible", 1)));
}
