namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Selective Adaptation, held whole with what it means.</summary>
/// <exampledoc>Selective Adaptation</exampledoc>
[WholeLine]
public class SelectiveAdaptationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top seven cards of your library. choose from among them a card with flying, a card with first strike, and so on for double strike, deathtouch, haste, hexproof, indestructible, lifelink, menace, reach, trample, and vigilance. put one of the chosen cards onto the battlefield, the other chosen cards into your hand, and the rest into your graveyard"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    7,
                    Binding: "#2")),
            new Ir.ChooseForEach(
                new Ir.Reference("#2", "them"),
                [
                    "Flying",
                    "FirstStrike",
                    "DoubleStrike",
                    "Deathtouch",
                    "Haste",
                    "Hexproof",
                    "Indestructible",
                    "Lifelink",
                    "Menace",
                    "Reach",
                    "Trample",
                    "Vigilance"]),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Permanent],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#chosen", "it"))]),
                    1),
                new("Battlefield")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#chosen", "it"))],
                        Zone: new("Library"))),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "them"))],
                        Zone: new("Library"))),
                new("Graveyard", You))));
}
