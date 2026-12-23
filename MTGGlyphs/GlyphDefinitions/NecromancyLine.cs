namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Necromancy, held whole with what it means.</summary>
/// <exampledoc>Necromancy</exampledoc>
[WholeLine]
public class NecromancyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this enchantment enters, if it's on the battlefield, it becomes an aura with \"enchant creature put onto the battlefield with ", Nib.This, ".\" put target creature card from a graveyard onto the battlefield under your control and attach this enchantment to it. when this enchantment leaves the battlefield, that creature's controller sacrifices it"];

    public override Joiner Joiner => Joiner.None;

    // Reanimate any graveyard's creature, this enchantment its aura.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                    Binding: "#1"),
                new("Battlefield"),
                UnderControlOf: You),
            new Ir.Animate(ThisCard, Subtypes: ["Aura"], InAddition: true),
            new Ir.Attach(ThisCard, new Ir.Reference("#1", "that creature")),
            new Ir.Delayed(
                new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"]),
                new Ir.Conditional(
                    new Ir.IsInZone(new Ir.Reference("#1", "that creature"), new("Battlefield")),
                    new Ir.Sacrifice(
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature")),
                        new Ir.Reference("#1", "that creature")))),
            new Ir.Delayed(
                new Ir.ObjectEvent(new Ir.Reference("#1", "that creature"), ["LeavesTheBattlefield"]),
                new Ir.Conditional(
                    new Ir.IsInZone(ThisCard, new("Battlefield")),
                    new Ir.ChangeZone(ThisCard, new("Graveyard", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard)))))),
        new Ir.IsInZone(ThisCard, new("Battlefield")));
}
