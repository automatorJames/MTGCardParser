namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Parallel Thoughts, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Parallel Thoughts</exampledoc>
[Fallback]
public class ParallelThoughtsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would draw a card, you may instead put the top card of the pile you exiled into your hand"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.Draw(You, 1)),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Ir.Position.Top],
                            With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                            Zone: new("Exile")),
                        1),
                    new("Hand", You)),
                You)));
}
