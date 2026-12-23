namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Narset of the Ancient Way, held whole with what it means.</summary>
/// <exampledoc>Narset of the Ancient Way</exampledoc>
[WholeLine]
public class NarsetOfTheAncientWayLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−2]: draw a card, then you may discard a card. when you discard a nonland card this way, narset deals damage equal to that card's mana value to target creature or planeswalker"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.LoyaltyAbility(-2, Steps(new Ir.Draw(You, 1), new Ir.Optional(new Ir.Discard(You, 1), You))),
            new Ir.TriggeredAbility(
                new Ir.PlayerAction(
                    You,
                    "Discard",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)]))),
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            new Ir.CharacteristicOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), "ManaValue"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([CardType.Creature, CardType.Planeswalker]),
                                Binding: "#2"))]))]);
}
