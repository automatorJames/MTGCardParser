namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Pirated Copy, held whole with what it means.</summary>
/// <exampledoc>Pirated Copy</exampledoc>
[Fallback]
public class PiratedCopyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have this creature enter as a copy of any creature on the battlefield, except it's a pirate in addition to its other types and it has \"whenever this creature or another creature with the same name deals combat damage to a player, you draw a card"];

    // As Evil Twin.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Zone: new("Battlefield"))),
                "EntersAs",
                Exceptions: [
                    new Ir.Animate(new Ir.Reference(null, "it"), Subtypes: ["Pirate"], InAddition: true),
                    new Ir.GrantAbility(
                        new Ir.Reference(null, "it"),
                        new Ir.TriggeredAbility(
                            new Ir.ObjectEvent(
                                new Ir.Union(
                                    [
                                        ThisCard,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Any,
                                            new([CardType.Creature], With: [new Ir.SharesCharacteristic("Name", ThisCard)]),
                                            Other: true)],
                                    Ir.Connective.Or),
                                ["DealsCombatDamageToAPlayer"]),
                            new Ir.Draw(You, 1)))]),
            You));
}
