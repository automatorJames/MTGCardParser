namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Scorching Lava, held whole with what it means.</summary>
/// <exampledoc>Scorching Lava</exampledoc>
[WholeLine]
public class ScorchingLavaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals 2 damage to any target. if this spell was kicked, that creature can't be regenerated this turn and if it would die this turn, exile it instead"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [new(2, new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#1"))]),
            new Ir.Conditional(
                new Ir.WasCastWith(ThisCard, "Kicked"),
                Steps(
                    new Ir.CantBeRegenerated(new Ir.Reference("#1", "that creature"), new Ir.ThisTurn()),
                    new Ir.Replacement(
                        new Ir.ObjectEvent(new Ir.Reference("#1", "it"), ["Dies"]),
                        new Ir.Exile(new Ir.Reference("#1", "it")),
                        new Ir.ThisTurn())))));
}
