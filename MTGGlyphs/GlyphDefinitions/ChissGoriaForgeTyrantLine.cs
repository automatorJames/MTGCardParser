namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Chiss-Goria, Forge Tyrant, held whole with what it means.</summary>
/// <exampledoc>Chiss-Goria, Forge Tyrant</exampledoc>
[WholeLine]
public class ChissGoriaForgeTyrantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever chiss-goria attacks, exile the top five cards of your library. you may cast an artifact spell from among them this turn. if you do, it has affinity for artifacts"];

    // Affinity is the spell's, not Chiss-Goria's: {1} less for each artifact.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    5,
                    Binding: "#1")),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Spell], [CardType.Artifact, FromAmongCards.AmongThem]),
                        1),
                    Duration: new Ir.ThisTurn()),
                You),
            new Ir.Lasting(
                new Ir.CostModification(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Spell],
                            [CardType.Artifact],
                            With: [new Ir.CastBy(You, "Cast", "Exile"), new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                    new(["{1}"]),
                    "Less",
                    "Cast",
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], Controller: YouControl)))),
                new Ir.ThisTurn())));
}
