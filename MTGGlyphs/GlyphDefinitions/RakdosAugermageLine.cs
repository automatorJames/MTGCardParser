namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rakdos Augermage, held whole with what it means.</summary>
/// <exampledoc>Rakdos Augermage</exampledoc>
[WholeLine]
public class RakdosAugermageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: reveal your hand and discard a card of target opponent's choice. then that player reveals their hand and discards a card of your choice. activate only as a sorcery"];

    // Dark Inquiry's reveal, choice and discard, once each way.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.Reveal(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                    new Ir.ChooseCards(
                        new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                        1,
                        new([Ir.ObjectKind.Card]),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))),
                    new Ir.Discard(
                        You,
                        null,
                        new(With: [new Ir.Related(Ir.Relation.Is, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))])),
                    new Ir.Reveal(
                        new Ir.Reference("#1", "that player", "opponent"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "that player", "opponent"))))),
                    new Ir.ChooseCards(
                        You,
                        1,
                        new([Ir.ObjectKind.Card]),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "that player", "opponent"))))),
                    new Ir.Discard(
                        new Ir.Reference("#1", "that player", "opponent"),
                        null,
                        new(With: [new Ir.Related(Ir.Relation.Is, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))])))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
