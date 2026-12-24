namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Search for Survivors, held whole with what it means.</summary>
/// <exampledoc>Search for Survivors</exampledoc>
[WholeLine]
public class SearchForSurvivorsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reorder your graveyard at random. an opponent chooses a card at random in your graveyard. if it's a creature card, put it onto the battlefield. otherwise, exile it"];

    // The graveyard shuffled, then a card of it by lot.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ReorderGraveyardAtRandom(You),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.AnyOpponent),
                ["RandomObject"],
                From: [new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))]),
            new Ir.Conditional(
                new Ir.IsKind(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])),
                    [CardType.Creature]),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])),
                    new("Battlefield")),
                new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen]))))));
}
