namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Animate Dead, held whole with what it means.</summary>
/// <exampledoc>Animate Dead</exampledoc>
[WholeLine]
public class AnimateDeadLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this aura enters, if it's on the battlefield, it loses \"enchant creature card in a graveyard\" and gains \"enchant creature put onto the battlefield with this aura.\" return enchanted creature card to the battlefield under your control and attach this aura to it. when this aura leaves the battlefield, that creature's controller sacrifices it"];

    public override Joiner Joiner => Joiner.None;

    // The enchanted graveyard creature returns with this as its aura.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
                new("Battlefield"),
                UnderControlOf: You),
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
