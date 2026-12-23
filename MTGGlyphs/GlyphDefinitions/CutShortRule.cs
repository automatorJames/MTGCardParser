namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cut Short, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Cut Short</exampledoc>
[Fallback]
public class CutShortRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target planeswalker that was activated this turn or tapped creature"];

    // Destroys target tapped creature or planeswalker whose ability was activated this turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [CardType.Creature, CardType.Planeswalker],
                    With: [
                        new Ir.Satisfying(
                            new Ir.Or(
                                [
                                    new Ir.And(
                                        [
                                            new Ir.ObjectIs(new Ir.Reference(null, "who"), [CardType.Creature]),
                                            new Ir.ObjectIs(new Ir.Reference(null, "who"), [TapState.Tapped])]),
                                    new Ir.IsKind(
                                        new Ir.Reference(null, "who"),
                                        [CardType.Planeswalker],
                                        Qualified: new(With: [new Ir.ActedOn(null, "ActivatedAbility")]))]))]),
                Binding: "#1")));
}
