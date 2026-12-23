namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hew the Entwood, held whole with what it means.</summary>
/// <exampledoc>Hew the Entwood</exampledoc>
[WholeLine]
public class HewTheEntwoodLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sacrifice any number of lands. reveal the top x cards of your library, where x is the number of lands sacrificed this way. choose any number of artifact and/or land cards revealed this way. put all nonland cards chosen this way onto the battlefield, then put all land cards chosen this way onto the battlefield tapped, then put the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Sacrifice(
                You,
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land]), new Ir.Special("AnyNumber"), Binding: "#1")),
            new Ir.LetVariable(
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        new Ir.Variable("X"),
                        Binding: "#2")),
                "X",
                new Ir.CountOf(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Land], [Ir.AffectedThisWay.SacrificedThisWay])))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Artifact, Not(CardType.Land)],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "them"))]),
                    new Ir.Special("AnyNumber")),
                new("Battlefield")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Land],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "them"))]),
                    new Ir.Special("AnyNumber")),
                new("Battlefield"),
                true),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "them"))],
                        Zone: new("Library", You))),
                new("Library", You, "Bottom", "RandomOrder"))));
}
