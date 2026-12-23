namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Minamo's Meddling, held whole with what it means.</summary>
/// <exampledoc>Minamo's Meddling</exampledoc>
[WholeLine]
public class MinamosMeddlingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target spell. that spell's controller reveals their hand, then discards each card with the same name as a card spliced onto that spell"];

    // Counter it; its controller discards the cards spliced onto it.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            Steps(
                new Ir.Reveal(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell")),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            Zone: new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell")))))),
                new Ir.Discard(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell")),
                    new Ir.Special("All"),
                    new(With: [new Ir.Related(Ir.Relation.SplicedOnto, new Ir.Reference("#1", "that spell"))]))),
            new Ir.CounterSpell(new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1"))));
}
