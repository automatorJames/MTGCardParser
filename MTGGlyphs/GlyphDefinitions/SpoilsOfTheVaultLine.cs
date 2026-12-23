namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Spoils of the Vault, held whole with what it means.</summary>
/// <exampledoc>Spoils of the Vault</exampledoc>
[WholeLine]
public class SpoilsOfTheVaultLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a card name. reveal cards from the top of your library until you reveal a card with that name, then put that card into your hand. exile all other cards revealed this way, and you lose 1 life for each of the exiled cards"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, ["CardName"]),
            new Ir.RevealUntil(
                You,
                "Reveal",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Reveal",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], With: [new Ir.OfChosen("Name")]),
                        Binding: "#1"))),
            new Ir.ChangeZone(new Ir.Reference("#1", "that card"), new("Hand", You)),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card]), Binding: "#2")),
            new Ir.LoseLife(
                You,
                new Ir.CountOf(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay]))))));
}
