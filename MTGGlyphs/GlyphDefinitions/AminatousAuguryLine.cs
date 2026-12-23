namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aminatou's Augury, held whole with what it means.</summary>
/// <exampledoc>Aminatou's Augury</exampledoc>
[WholeLine]
public class AminatousAuguryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top eight cards of your library. you may put a land card from among them onto the battlefield. until end of turn, for each nonland card type, you may cast a spell of that type from among the exiled cards without paying its mana cost"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    8,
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
                    new("Battlefield")),
                You),
            new Ir.PlayCard(
                You,
                new Ir.Reference("#1", "them"),
                "Exile",
                true,
                Duration: new Ir.UntilPhase(new("EndOfTurn")),
                OnePerCardType: true)));
}
