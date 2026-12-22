namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Mosswood Dreadknight // Dread Whispers, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mosswood Dreadknight // Dread Whispers</exampledoc>
[Dependent]
public class MosswoodDreadknightEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast it from your graveyard as an adventure until the end of your next turn"];

    // The cast is not restricted to the adventure half
    public Ir.IrNode Means => new Ir.MayPlayFrom(
        You,
        [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [PermanentSubtype.Adventure])))],
        new("Graveyard", You),
        Duration: new Ir.UntilPhase(new("EndOfTurn", Whose: You, Next: true)),
        Among: ThisCard);
}
