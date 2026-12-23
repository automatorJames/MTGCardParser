namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Second Guess, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Second Guess</exampledoc>
[Fallback]
public class SecondGuessRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target spell that's the second spell cast this turn"];

    // The spell ordinal counted among every player's spells this turn (SpellTurnScope ThisTurnByAnyone), not only its controller's.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.CounterSpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([Ir.ObjectKind.Spell], [SpellOrdinal.Second, new("ThisTurnByAnyone", Vocabulary: "SpellTurnScope")]),
                Binding: "#1")));
}
