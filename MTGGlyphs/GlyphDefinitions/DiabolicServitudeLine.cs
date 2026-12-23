namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Diabolic Servitude, held whole with what it means.</summary>
/// <exampledoc>Diabolic Servitude</exampledoc>
[WholeLine]
public class DiabolicServitudeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this enchantment enters, return target creature card from your graveyard to the battlefield"];

    // The creature returned, tied to this enchantment both ways.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                    Binding: "#1"),
                new("Battlefield")),
            new Ir.Delayed(
                new Ir.ObjectEvent(
                    new Ir.Reference("#1", "the creature put onto the battlefield with this enchantment"),
                    ["Dies"]),
                Steps(
                    new Ir.Exile(new Ir.Reference("#1", "the creature put onto the battlefield with this enchantment")),
                    new Ir.ChangeZone(ThisCard, new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard))))),
            new Ir.Delayed(
                new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"]),
                new Ir.Conditional(
                    new Ir.IsInZone(
                        new Ir.Reference("#1", "the creature put onto the battlefield with this enchantment"),
                        new("Battlefield")),
                    new Ir.Exile(new Ir.Reference("#1", "the creature put onto the battlefield with this enchantment"))))));
}
