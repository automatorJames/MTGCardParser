namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ashes of the Fallen, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ashes of the Fallen</exampledoc>
[Fallback]
public class AshesOfTheFallenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature card in your graveyard has the chosen creature type in addition to its other types"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.BecomesAspect(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You))),
            [TypeDesignation.ChosenType],
            true,
            Verb: "Has"));
}
