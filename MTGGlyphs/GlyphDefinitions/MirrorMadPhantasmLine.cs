namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mirror-Mad Phantasm, held whole with what it means.</summary>
/// <exampledoc>Mirror-Mad Phantasm</exampledoc>
[WholeLine]
public class MirrorMadPhantasmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{u}: this creature's owner shuffles it into their library. if that player does, they reveal cards from the top of that library until a card named ", Nib.This, " is revealed. the player puts that card onto the battlefield and all other cards revealed this way into their graveyard"];

    // One sequence: the owner shuffles it in; if that happened, that player reveals until a card named this, puts it onto the battlefield and the other revealed cards into their graveyard.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}", "{u}"])],
        Steps(
            new Ir.PlayerDoes(
                new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard),
                new Ir.ShuffleInto(ThisCard, new("Library", Player(Ir.PlayerKind.ThatPlayer)))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.PlayerDoes(
                    new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard),
                    Steps(
                        new Ir.RevealUntil(
                            You,
                            "Reveal",
                            new("Library", You),
                            new Ir.PlayerAction(
                                You,
                                "Reveal",
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Ir.Distinction.NamedThis])))),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Distinction.NamedThis])),
                            new("Battlefield")),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                            new("Graveyard", You)))))));
}
