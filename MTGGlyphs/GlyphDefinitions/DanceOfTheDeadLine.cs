namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dance of the Dead, held whole with what it means.</summary>
/// <exampledoc>Dance of the Dead</exampledoc>
[WholeLine]
public class DanceOfTheDeadLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this aura enters, if it's on the battlefield, it loses \"enchant creature card in a graveyard\" and gains \"enchant creature put onto the battlefield with this aura.\" put enchanted creature card onto the battlefield tapped under your control and attach this aura to it. when this aura leaves the battlefield, that creature's controller sacrifices it"];

    public override Joiner Joiner => Joiner.None;

    // Animate Dead's return, tapped.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
                new("Battlefield"),
                true,
                You),
            new Ir.Attach(ThisCard, new Ir.Reference("#1", "that creature")),
            new Ir.Delayed(
                new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"]),
                new Ir.Conditional(
                    new Ir.IsInZone(new Ir.Reference("#1", "that creature"), new("Battlefield")),
                    new Ir.Sacrifice(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature")),
                        new Ir.Reference("#1", "that creature"))))),
        new Ir.IsInZone(ThisCard, new("Battlefield")));
}
