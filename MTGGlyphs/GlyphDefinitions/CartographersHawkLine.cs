namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cartographer's Hawk, held whole with what it means.</summary>
/// <exampledoc>Cartographer's Hawk</exampledoc>
[WholeLine]
public class CartographersHawkLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature deals combat damage to a player who controls more lands than you, return it to its owner's hand. if you do, you may search your library for a plains card, put it onto the battlefield tapped, then shuffle"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            ThisCard,
            ["DealsCombatDamageToAPlayer"],
            While: new Ir.CompareControl(
                Player(Ir.PlayerKind.AnyOpponent),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land])),
                "AtLeast",
                You)),
        Steps(
            new Ir.ChangeZone(ThisCard, new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Qualifiers: [CreatureType.Plains], Zone: new("Library")), 1)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        true),
                    Ending: new Ir.Shuffle(),
                    Optional: true))));
}
