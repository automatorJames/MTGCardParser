namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bounty of Skemfar, held whole with what it means.</summary>
/// <exampledoc>Bounty of Skemfar</exampledoc>
[WholeLine]
public class BountyOfSkemfarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top six cards of your library. you may put up to one land card from among them onto the battlefield tapped and up to one elf card from among them into your hand. put the rest on the bottom of your library in a random order"];

    // As Shigeki, twice.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    6,
                    Binding: "#1")),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Land],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                        1),
                    new("Battlefield"),
                    true),
                You),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CreatureType.Elf],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))],
                            Zone: new("Library", You)),
                        1),
                    new("Hand", You)),
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))],
                        Zone: new("Library", You))),
                new("Library", You, "Bottom", "RandomOrder"))));
}
