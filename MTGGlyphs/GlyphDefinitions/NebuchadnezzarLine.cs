namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nebuchadnezzar, held whole with what it means.</summary>
/// <exampledoc>Nebuchadnezzar</exampledoc>
[WholeLine]
public class NebuchadnezzarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}, {t}: choose a card name. target opponent reveals x cards at random from their hand. then that player discards all cards with that name revealed this way. activate only during your turn"];

    // The first x cards of the hand are revealed rather than x at random.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{x}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.ChooseEffect(You, ["CardName"]),
                    new Ir.Reveal(
                        new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Manner.AtRandom], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))),
                            new Ir.Variable("X"))),
                    new Ir.Discard(
                        Player(Ir.PlayerKind.ThatPlayer),
                        new Ir.Special("All"),
                        new([Ir.ObjectKind.Card], [new("Revealed", Vocabulary: "Provenance")], With: [new Ir.OfChosen("Name")])))),
            new Ir.ActivationLimits([new("During", new("Turn", Whose: You))])]);
}
