namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cryptic Gateway, held whole with what it means.</summary>
/// <exampledoc>Cryptic Gateway</exampledoc>
[WholeLine]
public class CrypticGatewayLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["tap two untapped creatures you control: you may put a creature card from your hand that shares a creature type with each creature tapped this way onto the battlefield"];

    // Tap two untapped creatures you control: you may put a creature card from hand sharing a creature type with each creature tapped this way onto the battlefield.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.ActionCost(
                new Ir.Tap(
                    new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature], [TapState.Untapped], YouControl), 2)))],
        new Ir.Optional(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [CardType.Creature],
                        With: [
                            new Ir.SharesCharacteristic(
                                "CreatureType",
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [ThisWayAction.Tapped])))],
                        Zone: new("Hand", You))),
                new("Battlefield")),
            You));
}
