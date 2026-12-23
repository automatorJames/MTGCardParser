namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grub, Notorious Auntie, held whole with what it means.</summary>
/// <exampledoc>Grub, Notorious Auntie</exampledoc>
[WholeLine]
public class GrubNotoriousAuntieLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever grub attacks, you may blight 1. if you do, create a tapped and attacking token that's a copy of the blighted creature, except it has \"at the beginning of the end step, sacrifice this token"];

    // If you blighted, a tapped and attacking copy of the blighted creature that sacrifices itself at the end step.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Optional(new Ir.KeywordAction([new("Blight", 1)]), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.CreateTokens(
                    new Ir.TokenCopy(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                        true,
                        Exceptions: [
                            new Ir.GrantAbility(
                                new Ir.Reference(null, "it"),
                                new Ir.TriggeredAbility(
                                    new Ir.PhaseEvent(new("EndStep", "Beginning")),
                                    new Ir.Sacrifice(new Ir.Reference(null, "it"), ThisCard)))],
                        Attacking: true),
                    1))));
}
