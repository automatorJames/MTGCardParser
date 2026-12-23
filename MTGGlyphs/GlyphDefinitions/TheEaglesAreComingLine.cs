namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Eagles Are Coming!, held whole with what it means.</summary>
/// <exampledoc>The Eagles Are Coming!</exampledoc>
[WholeLine]
public class TheEaglesAreComingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target creature you own. if this spell was kicked, instead choose any number of target creatures you own. return each chosen creature to your hand. at the beginning of the next upkeep, create a 4/4 white bird soldier creature token with flying for each creature returned to your hand this way"];

    // Creatures you own bounced, a 4/4 flying bird for each at the next upkeep.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.WasCastWith(ThisCard, "Kicked"),
            Steps(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(You, "Own")),
                        new Ir.Special("AnyNumber"),
                        Binding: "#2"),
                    new("Hand", You)),
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("Upkeep", "Beginning", Next: true)),
                    new Ir.CreateTokens(
                        new Ir.TokenSpec(["Creature"], ["Bird", "Soldier"], ["White"], 4, 4, Keywords: [new("Flying")]),
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "each chosen creature"))],
                                    Zone: new("Hand", You))))))),
            Steps(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(You, "Own")),
                        Binding: "#1"),
                    new("Hand", You)),
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("Upkeep", "Beginning", Next: true)),
                    new Ir.CreateTokens(
                        new Ir.TokenSpec(["Creature"], ["Bird", "Soldier"], ["White"], 4, 4, Keywords: [new("Flying")]),
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "each chosen creature"))],
                                    Zone: new("Hand", You)))))))));
}
