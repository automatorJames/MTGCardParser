namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Intuition, held whole with what it means.</summary>
/// <exampledoc>Intuition</exampledoc>
[WholeLine]
public class IntuitionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for three cards and reveal them. target opponent chooses one. put that card into your hand and the rest into your graveyard. then shuffle"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.SearchLibrary(
            You,
            "Library",
            [new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Zone: new("Library")), 3, Binding: "#1")],
            true,
            Steps(
                new Ir.ChooseCards(
                    Player(Ir.PlayerKind.TargetOpponent),
                    1,
                    new([Ir.ObjectKind.Card]),
                    new Ir.Reference("#1", "them")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Chosen])),
                    new("Hand", You)),
                new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Graveyard", You))),
            new Ir.Shuffle(You)));
}
