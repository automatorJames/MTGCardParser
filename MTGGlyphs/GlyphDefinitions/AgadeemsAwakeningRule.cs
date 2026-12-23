namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Agadeem's Awakening // Agadeem, the Undercrypt, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Agadeem's Awakening // Agadeem, the Undercrypt</exampledoc>
[Fallback]
public class AgadeemsAwakeningRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return from your graveyard to the battlefield any number of target creature cards that each have a different mana value x or less"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [
                        new Ir.Distinct("ManaValue"),
                        new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.LessOrEqual)],
                    Zone: new("Graveyard", You)),
                new Ir.Special("AnyNumber"),
                Binding: "#1"),
            new("Battlefield")));
}
