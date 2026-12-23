namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of World War Hulk, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>World War Hulk</exampledoc>
[Fallback]
public class WorldWarHulkRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — the next red or green creature spell you cast this turn can be cast without paying its mana cost"];

    // The free cast is not limited to the next such spell.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1],
        new Ir.CostModification(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [CardType.Creature, SpellOrdinal.Next, SpellTurnScope.ThisTurn],
                    With: [new Ir.QualifierChoice([ManaColor.Red, ManaColor.Green]), new Ir.CastBy(You, "Cast", ThisTurn: true)])),
            new([]),
            "Free",
            "Cast"));
}
