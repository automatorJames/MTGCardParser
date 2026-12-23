namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Urza's Bauble, held whole with what it means.</summary>
/// <exampledoc>Urza's Bauble</exampledoc>
[WholeLine]
public class UrzasBaubleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, sacrifice this artifact: look at a card at random in target player's hand. you draw a card at the beginning of the next turn's upkeep"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Ir.Manner.AtRandom],
                        Zone: new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))),
                    1)),
            new Ir.Delayed(new Ir.PhaseEvent(new("Upkeep", "Beginning", Next: true)), new Ir.Draw(You, 1))));
}
