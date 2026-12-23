namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Royal Decree, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Royal Decree</exampledoc>
[Fallback]
public class RoyalDecreeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a swamp, mountain, black permanent, or red permanent becomes tapped, this enchantment deals 1 damage to that permanent's controller"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Permanent],
                    With: [new Ir.QualifierChoice([LandType.Swamp, LandType.Mountain, ManaColor.Black, ManaColor.Red])]),
                Binding: "#1"),
            ["BecomesTapped"]),
        new Ir.DealDamage(
            ThisCard,
            [new(1, new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that permanent's")))]));
}
