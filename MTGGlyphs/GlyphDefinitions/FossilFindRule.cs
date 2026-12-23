namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fossil Find, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Fossil Find</exampledoc>
[Fallback]
public class FossilFindRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return a card at random from your graveyard to your hand, then reorder your graveyard as you choose"];

    // Reordering the graveyard changes nothing for the engine.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Ir.Manner.AtRandom], Zone: new("Graveyard", You))),
            new("Hand", You)));
}
