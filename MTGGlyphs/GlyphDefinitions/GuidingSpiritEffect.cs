namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Guiding Spirit, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Guiding Spirit</exampledoc>
[Dependent]
public class GuidingSpiritEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if the top card of target player's graveyard is a creature card, put that card on top of that player's library"];

    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.IsKind(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new(
                    [Ir.ObjectKind.Card],
                    [Ir.Position.Top],
                    Zone: new("Graveyard", new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))),
                1,
                Binding: "#2"),
            [CardType.Creature]),
        new Ir.ChangeZone(new Ir.Reference("#2", "that card"), new("Library", new Ir.Reference("#1", "that player"), "Top")));
}
