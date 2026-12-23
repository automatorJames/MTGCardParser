namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tawnos's Coffin, held whole with what it means.</summary>
/// <exampledoc>Tawnos's Coffin</exampledoc>
[WholeLine]
public class TawnossCoffinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}, {t}: exile target creature and all auras attached to it. note the number and kind of counters that were on that creature. when this artifact leaves the battlefield or becomes untapped, return that exiled card to the battlefield under its owner's control tapped with the noted number and kind of counters on it. if you do, return the other exiled cards to the battlefield under their owner's control attached to that permanent"];

    // Exile a creature and its auras, noting its counters; when this leaves or untaps, return it tapped with them, its auras attached.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{3}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.NoteCounters(new Ir.Reference("#1", "that creature")),
                    new Ir.Exile(
                        new Ir.Union(
                            [
                                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [CreatureType.Aura],
                                        With: [new Ir.Related(Ir.Relation.AttachedTo, new Ir.Reference("#1", "it", "creature"))]),
                                    Binding: "#2")])))),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield", "BecomesUntapped"]),
                new Ir.ReturnExiledWithNotedCounters())]);
}
