namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Death's Oasis, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Death's Oasis</exampledoc>
[Fallback]
public class DeathsOasisRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["then return a creature card with lesser mana value than the creature that died from your graveyard to your hand"];

    public Ir.IrNode Means => new Ir.ChangeZone(
        new Ir.ObjectSelector(
            Ir.Quantifier.Any,
            new(
                [Ir.ObjectKind.Card],
                [CardType.Creature],
                With: [
                    new Ir.CharacteristicCompared(
                        "ManaValue",
                        Ir.Comparison.Less,
                        new Ir.Reference("#1", "the creature that died"),
                        "ManaValue")],
                Zone: new("Graveyard", You))),
        new("Hand", You));
}
