namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ironclaw Curse, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ironclaw Curse</exampledoc>
[Fallback]
public class IronclawCurseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature can't block creatures with power equal to or greater than the enchanted creature's toughness"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
            ["Block"],
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.CharacteristicCompared(
                            "Power",
                            Ir.Comparison.GreaterOrEqual,
                            new Ir.Reference("#1", "the enchanted creature"),
                            "Toughness")]))));
}
