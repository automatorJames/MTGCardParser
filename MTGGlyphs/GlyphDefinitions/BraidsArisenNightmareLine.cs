namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Braids, Arisen Nightmare, held whole with what it means.</summary>
/// <exampledoc>Braids, Arisen Nightmare</exampledoc>
[WholeLine]
public class BraidsArisenNightmareLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, you may sacrifice an artifact, creature, enchantment, land, or planeswalker. if you do, each opponent may sacrifice a permanent of their choice that shares a card type with it. for each opponent who doesn't, that player loses 2 life and you draw a card"];

    // All of it hangs on your sacrifice, the loss of an opponent who sacrifices nothing as well, and "it" is what you sacrificed.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Sequence(
            [
                new Ir.Optional(
                    new Ir.Sacrifice(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Artifact, CardType.Creature, CardType.Enchantment, CardType.Land, CardType.Planeswalker]),
                            Binding: "#1")),
                    You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    new Ir.Sequence(
                        [
                            new Ir.Optional(
                                new Ir.Sacrifice(
                                    new Ir.PlayerSelector(Ir.PlayerKind.EachOpponent),
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Any,
                                        new([CardType.Permanent], With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#1", "it", "permanent")), new Ir.ChosenBy(new Ir.PlayerSelector(Ir.PlayerKind.ThatPlayer))]),
                                        Binding: "#2")),
                                new Ir.PlayerSelector(Ir.PlayerKind.EachOpponent)),
                            new Ir.Conditional(
                                new Ir.OutcomeCondition(new Ir.PlayerSelector(Ir.PlayerKind.EachOpponent), "DidNot"),
                                new Ir.Sequence(
                                    [
                                        new Ir.LoseLife(new Ir.PlayerSelector(Ir.PlayerKind.EachOpponent), new Ir.Fixed(2)),
                                        new Ir.Draw(You, new Ir.Fixed(1))]))]))]));
}
