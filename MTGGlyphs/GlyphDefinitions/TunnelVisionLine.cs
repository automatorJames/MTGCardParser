namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tunnel Vision, held whole with what it means.</summary>
/// <exampledoc>Tunnel Vision</exampledoc>
[WholeLine]
public class TunnelVisionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a card name. target player reveals cards from the top of their library until a card with that name is revealed. if it is, that player puts the rest of the revealed cards into their graveyard and puts the card with the chosen name on top of their library. otherwise, the player shuffles"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, ["CardName"]),
            new Ir.RevealUntil(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                "Reveal",
                new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                new Ir.PlayerAction(
                    new Ir.Reference("#1", "they"),
                    "Reveal",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], With: [new Ir.OfChosen("Name")]),
                        Binding: "#2"))),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], With: [new Ir.OfChosen("Name")])), "Revealed"),
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))),
                    new Ir.ChangeZone(new Ir.Reference("#2", "that card"), new("Library", Player(Ir.PlayerKind.ThatPlayer), "Top"))),
                new Ir.Shuffle(new Ir.Reference("#1", "they")))));
}
