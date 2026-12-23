namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Daretti, Ingenious Iconoclast, held whole with what it means.</summary>
/// <exampledoc>Daretti, Ingenious Iconoclast</exampledoc>
[WholeLine]
public class DarettiIngeniousIconoclastLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−6]: choose target artifact card in a graveyard or artifact on the battlefield. create three tokens that are copies of it"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -6,
        new Ir.CreateTokens(
            new Ir.TokenCopy(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Artifact],
                                Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                            Binding: "#1"),
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Artifact]), Binding: "#1")],
                    Ir.Connective.Or)),
            3));
}
