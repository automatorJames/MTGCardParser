namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Namor the Sub-Mariner, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Namor the Sub-Mariner</exampledoc>
[Fallback]
public class NamorTheSubMarinerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a noncreature spell with one or more blue mana symbols in its mana cost, create that many 1/1 blue merfolk creature tokens"];

    // Blue mana symbols in the spell's mana cost (Devotion over the spell): the trigger's condition and the number of tokens.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [Not(CardType.Creature)]))),
        new Ir.CreateTokens(
            new Ir.TokenSpec(["Creature"], ["Merfolk"], ["Blue"], 1, 1),
            new Ir.Devotion(["Blue"], new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell])))),
        new Ir.CompareCount(
            new Ir.Devotion(["Blue"], new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell]))),
            Ir.Comparison.GreaterOrEqual,
            1));
}
