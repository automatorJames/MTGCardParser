namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Riku of Many Paths, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Riku of Many Paths</exampledoc>
[Fallback]
public class RikuOfManyPathsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a modal spell, choose up to x, where x is the number of times you chose a mode for that spell —"];

    // Choose up to as many modes as the modal spell cast had.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [new("Modal", Vocabulary: "SpellStatus")]))),
        new Ir.LetVariable(new Ir.ChooseModes("UpToX"), "X", new Ir.Special("TimesModesChosenForThatSpell")));
}
