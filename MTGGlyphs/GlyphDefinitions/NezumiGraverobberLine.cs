namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nezumi Graverobber, held whole with what it means.</summary>
/// <exampledoc>Nezumi Graverobber // Nighteyes the Desecrator</exampledoc>
[WholeLine]
public class NezumiGraverobberLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{b}: exile target card from an opponent's graveyard. if no cards are in that graveyard, flip this creature"];

    // Flipping is modeled as transforming.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}", "{b}"])],
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                Zone: new("Graveyard", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")))))),
                    Ir.Comparison.Equal,
                    0),
                new Ir.Transform(ThisCard))));
}
