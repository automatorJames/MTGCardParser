namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sinister Waltz, held whole with what it means.</summary>
/// <exampledoc>Sinister Waltz</exampledoc>
[WholeLine]
public class SinisterWaltzLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose three target creature cards in your graveyard. return two of them at random to the battlefield and put the other on the bottom of your library"];

    // Two of the three at random.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                        3,
                        Binding: "#1")]),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        Qualifiers: [Ir.Manner.AtRandom],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                    2),
                new("Battlefield")),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new()), new("Library", You, "Bottom"))));
}
