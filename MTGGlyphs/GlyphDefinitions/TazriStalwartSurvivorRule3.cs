namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tazri, Stalwart Survivor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tazri, Stalwart Survivor</exampledoc>
[TokenizationOrder(-9)]
public class TazriStalwartSurvivorRule3 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put all creature cards with activated abilities that aren't mana abilities from among the milled cards into your hand"];

    // Mill five, keep the creatures with activated abilities.
    public Ir.IrNode Means => new Ir.ChangeZone(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [Ir.ObjectKind.Card],
                [
                    CardType.Creature,
                    new("NonManaActivatedAbility", Vocabulary: "AbilityPresence"),
                    Ir.AffectedThisWay.MilledThisWay])),
        new("Hand", You));
}
