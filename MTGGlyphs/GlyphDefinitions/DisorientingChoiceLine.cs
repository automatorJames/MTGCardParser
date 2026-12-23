namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Disorienting Choice, held whole with what it means.</summary>
/// <exampledoc>Disorienting Choice</exampledoc>
[WholeLine]
public class DisorientingChoiceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each opponent, choose up to one target artifact or enchantment that player controls. for each permanent chosen this way, its controller may exile it. then if one or more of the chosen permanents are still on the battlefield, you search your library for up to that many land cards, put them onto the battlefield tapped, then shuffle"];

    // One opponent, so one permanent and one land.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            Controller: new(Player(Ir.PlayerKind.EachOpponent)),
                            With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Enchantment])],
                            Zone: new("Battlefield")),
                        UpTo: true,
                        Binding: "#1")]),
            new Ir.Optional(
                new Ir.PlayerDoes(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")),
                    new Ir.Exile(new Ir.Reference("#1", "it"))),
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its"))),
            new Ir.Conditional(
                new Ir.IsInZone(new Ir.Reference("#1", "it"), new("Battlefield")),
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Qualifiers: [CardType.Land], Zone: new("Library")), 1, true)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        true),
                    Ending: new Ir.Shuffle()))));
}
