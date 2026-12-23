namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sword of Hearth and Home, held whole with what it means.</summary>
/// <exampledoc>Sword of Hearth and Home</exampledoc>
[WholeLine]
public class SwordOfHearthAndHomeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever equipped creature deals combat damage to a player, exile up to one target creature you own, then search your library for a basic land card. put both cards onto the battlefield under your control, then shuffle"];

    // The creature first, so that it sees the land arrive.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
            ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(You, "Own")),
                    UpTo: true,
                    Binding: "#2")),
            new Ir.ChangeZone(new Ir.Reference("#2", "it"), new("Battlefield"), UnderControlOf: You),
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(Qualifiers: [Supertype.Basic, CardType.Land], Zone: new("Library")),
                        1,
                        true)],
                Placement: new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Battlefield")),
                Ending: new Ir.Shuffle())));
}
