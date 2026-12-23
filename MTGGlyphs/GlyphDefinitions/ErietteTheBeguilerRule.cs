namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Eriette, the Beguiler, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Eriette, the Beguiler</exampledoc>
[Fallback]
public class ErietteTheBeguilerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an aura you control becomes attached to a nonland permanent an opponent controls with mana value less than or equal to that aura's mana value, gain control of that permanent for as long as that aura is attached to it"];

    // Control of what your aura enchants of an opponent's, mana value at most the aura's, while it stays attached.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Aura], Controller: YouControl), Binding: "#1"),
            ["BecomesAttached"],
            Other: new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Permanent], [Not(CardType.Land)], new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#2")),
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CharacteristicOf(new Ir.Reference("#2", "that permanent"), "ManaValue"),
                Ir.Comparison.LessOrEqual,
                new Ir.CharacteristicOf(new Ir.Reference("#1", "that aura"), "ManaValue")),
            new Ir.GainControl(
                You,
                new Ir.Reference("#2", "that permanent"),
                new Ir.While(new Ir.Did(new Ir.Remains(new Ir.Reference("#1", "that aura"), "Attached"))))));
}
