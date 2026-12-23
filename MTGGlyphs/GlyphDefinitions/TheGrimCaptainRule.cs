namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Grim Captain, held whole with what it means.</summary>
/// <exampledoc>The Grim Captain</exampledoc>
[Fallback]
public class TheGrimCaptainRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["then you may put an exiled creature card used to craft ", Nib.This, " onto the battlefield under your control tapped and attacking"];

    // Then you may put a creature card used to craft it onto the battlefield tapped and attacking.
    public Ir.IrNode Means => new Ir.Optional(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [new Ir.Related(Ir.Relation.UsedToCraft, ThisCard)],
                    Zone: new("Exile"))),
            new("Battlefield"),
            true,
            You,
            ["Attacking"]),
        You);
}
