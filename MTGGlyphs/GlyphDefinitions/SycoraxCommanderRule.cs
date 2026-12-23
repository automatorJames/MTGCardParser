namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sycorax Commander, held whole with what it means.</summary>
/// <exampledoc>Sycorax Commander</exampledoc>
[Fallback]
public class SycoraxCommanderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sanctified rules of combat — when this creature enters, each opponent faces a villainous choice — that opponent discards all the cards in their hand, then draws that many cards minus one, or this creature deals damage to that player equal to the number of cards in their hand"];

    // The opponent's choice.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "sanctified rules of combat",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
            new Ir.ChoiceOf(
                [
                    Steps(
                        new Ir.Discard(new Ir.Reference(null, "that player"), new Ir.Special("All")),
                        new Ir.Draw(
                            new Ir.Reference(null, "that player"),
                            new Ir.Adjusted(new Ir.Special("ThatMany"), Adjustment: -1))),
                    new Ir.DealDamage(
                        ThisCard,
                        [
                            new(
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference(null, "that player"))))),
                                new Ir.Reference(null, "that player"))])],
                Chooser: Player(Ir.PlayerKind.EachOpponent))));
}
