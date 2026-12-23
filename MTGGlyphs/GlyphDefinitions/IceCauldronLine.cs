namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ice Cauldron, held whole with what it means.</summary>
/// <exampledoc>Ice Cauldron</exampledoc>
[WholeLine]
public class IceCauldronLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}, {t}: you may exile a nonland card from your hand. you may cast that card for as long as it remains exiled. put a charge counter on this artifact and note the type and amount of mana spent to pay this activation cost. activate only if there are no charge counters on this artifact"];

    // {X}, {T}: exile a nonland card from your hand, castable while exiled; a charge counter, noting the mana spent. Only with no charge counters.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{x}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.Optional(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Card], [Not(CardType.Land)], Zone: new("Hand", You)))),
                        You),
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                            Duration: new Ir.While(new Ir.Did(new Ir.Remains(new Ir.Reference(null, "it"), "Exiled")))),
                        You),
                    new Ir.PutCounters(ThisCard, new("charge", 1)),
                    new Ir.NoteManaSpent())),
            new Ir.ActivationLimits([new("If", If: new Ir.HasCountersCondition(ThisCard, new("charge", 0)))])]);
}
