namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grinning Totem, held whole with what it means.</summary>
/// <exampledoc>Grinning Totem</exampledoc>
[WholeLine]
public class GrinningTotemLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}, sacrifice this artifact: search target opponent's library for a card and exile it. then that player shuffles. until the beginning of your next upkeep, you may play that card. at the beginning of your next upkeep, if you haven't played it, put it into its owner's graveyard"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.SearchLibrary(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                "Library",
                [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Zone: new("Library")), 1)],
                Placement: new Ir.Exile(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found]), Binding: "#2")),
                Ending: new Ir.Shuffle(Player(Ir.PlayerKind.ThatPlayer))),
            new Ir.PlayCard(
                You,
                new Ir.Reference("#2", "that card"),
                Duration: new Ir.UntilPhase(new("Upkeep", Whose: You, Next: true))),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You, true)),
                new Ir.Conditional(
                    new Ir.IsInZone(new Ir.Reference("#2", "it"), new("Exile")),
                    new Ir.ChangeZone(
                        new Ir.Reference("#2", "it"),
                        new("Graveyard", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#2", "its"))))))));
}
