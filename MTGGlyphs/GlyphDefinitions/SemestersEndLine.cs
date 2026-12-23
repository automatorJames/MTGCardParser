namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Semester's End, held whole with what it means.</summary>
/// <exampledoc>Semester's End</exampledoc>
[WholeLine]
public class SemestersEndLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile any number of target creatures and/or planeswalkers you control. at the beginning of the next end step, return each of them to the battlefield under its owner's control. each of them enters with an additional +1/+1 counter on it if it's a creature and an additional loyalty counter on it if it's a planeswalker"];

    // Planeswalkers get a +1/+1 counter here rather than a loyalty counter.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature, CardType.Planeswalker], Controller: YouControl),
                    new Ir.Special("AnyNumber"),
                    Binding: "#1")),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.ChangeZone(
                    new Ir.Reference("#1", "each of them"),
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")),
                    With: [
                        new Ir.Conditional(
                            new Ir.IsKind(new Ir.Reference(null, "it"), [CardType.Creature]),
                            new Ir.PutCounters(new Ir.Reference(null, "it"), new("+1/+1", 1, true))),
                        new Ir.Conditional(
                            new Ir.IsKind(new Ir.Reference(null, "it"), [CardType.Planeswalker]),
                            new Ir.PutCounters(new Ir.Reference(null, "it"), new("loyalty", 1, true)))]))));
}
