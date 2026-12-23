namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ghost-Lit Drifter, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Ghost-Lit Drifter</exampledoc>
/// <examplecapture>channel — {x}{u}, discard {this}: x target creatures gain flying until end of turn</examplecapture>
[Fallback]
public class GhostLitDrifterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["channel — {x}{u}, discard", Nib.This, ": x target creatures gain flying until end of turn"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Channel",
        new Ir.ActivatedAbility(
            [
                new Ir.PayMana(["{x}", "{u}"]),
                new Ir.ActionCost(new Ir.Discard(You, 1, new(With: [new Ir.Related(Ir.Relation.Is, ThisCard)])))],
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), new Ir.Variable("X"), Binding: "#1"),
                Keywords: [new("Flying")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
