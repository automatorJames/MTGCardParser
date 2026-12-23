namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rosheen, Roaring Prophet, held whole with what it means.</summary>
/// <exampledoc>Rosheen, Roaring Prophet</exampledoc>
[WholeLine]
public class RosheenRoaringProphetLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: reveal any number of cards with {x} in their mana cost in your hand. add {c}{c} for each card revealed this way. spend this mana only on costs that contain {x}"];

    // As Metalworker and Rosheen Meanderer.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.Reveal(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(With: [new Ir.ManaCostHas("{x}")], Zone: new("Hand", You)),
                            new Ir.Special("AnyNumber"))),
                    new Ir.ForEachOf(
                        new Ir.AddMana([new Ir.ManaAmount(["{c}", "{c}"])]),
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Those,
                                new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.RevealedThisWay])))))),
            new Ir.StaticAbility(new Ir.ManaRestriction("OnlyFor", [new("PayCostWithX", null)]))]);
}
