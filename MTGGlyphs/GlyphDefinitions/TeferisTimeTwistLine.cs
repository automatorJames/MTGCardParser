namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Teferi's Time Twist, held whole with what it means.</summary>
/// <exampledoc>Teferi's Time Twist</exampledoc>
[WholeLine]
public class TeferisTimeTwistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target permanent you control. return that card to the battlefield under its owner's control at the beginning of the next end step. if it enters as a creature, it enters with an additional +1/+1 counter on it"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent], Controller: YouControl), Binding: "#1")),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                Steps(
                    new Ir.ChangeZone(
                        new Ir.Reference("#1", "that card", "permanent"),
                        new("Battlefield"),
                        UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its", "permanent"))),
                    new Ir.Conditional(
                        new Ir.IsKind(new Ir.Reference("#1", "it", "permanent"), [CardType.Creature]),
                        new Ir.EntersBattlefield(
                            new Ir.Reference("#1", "it", "permanent"),
                            With: [new Ir.PutCounters(null, new("+1/+1", 1, true))]))))));
}
