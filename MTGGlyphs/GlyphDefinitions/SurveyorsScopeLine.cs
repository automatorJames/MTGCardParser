namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Surveyor's Scope, held whole with what it means.</summary>
/// <exampledoc>Surveyor's Scope</exampledoc>
[WholeLine]
public class SurveyorsScopeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, exile this artifact: search your library for up to x basic land cards, where x is the number of players who control at least two more lands than you. put those cards onto the battlefield, then shuffle"];

    // One opponent, so X is one or none; the library is shuffled either way.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf(), new Ir.ActionCost(new Ir.Exile(ThisCard))],
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Land], Controller: new(Player(Ir.PlayerKind.AnyOpponent))))),
                Ir.Comparison.GreaterOrEqual,
                new Ir.Adjusted(
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl))),
                    Adjustment: 2)),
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
                Ending: new Ir.Shuffle()),
            new Ir.Shuffle()));
}
