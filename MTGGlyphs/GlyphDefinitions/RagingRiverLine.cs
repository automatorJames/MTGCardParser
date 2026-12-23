namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Raging River, held whole with what it means.</summary>
/// <exampledoc>Raging River</exampledoc>
[WholeLine]
public class RagingRiverLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures you control attack, each defending player divides all creatures without flying they control into a \"left\" pile and a \"right\" pile. then, for each attacking creature you control, choose \"left\" or \"right.\" that creature can't be blocked this combat except by creatures with flying and creatures in a pile with the chosen label"];

    public override Joiner Joiner => Joiner.None;

    // The defender splits their grounded creatures into two piles; each attacker can be blocked only by flyers and the pile you choose for it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["Attacks"]),
        Steps(
            new Ir.SeparateIntoPiles(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        Controller: new(Player(Ir.PlayerKind.YourOpponents)),
                        With: [new Ir.HasKeywords(["Flying"], true)])),
                2),
            new Ir.ForEachOf(
                new Ir.ChoiceOf(
                    [
                        new Ir.CombatRestriction(
                            new Ir.Reference("#3", "that creature", "creature"),
                            ["BeBlocked"],
                            new Ir.Union(
                                [
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Creature], With: [new Ir.HasKeywords(["Flying"])])),
                                    new Ir.Reference("#pile1", "creatures in the left pile")],
                                Ir.Connective.Or),
                            Modifiers: ["Except"],
                            Duration: new Ir.ThisTurn()),
                        new Ir.CombatRestriction(
                            new Ir.Reference("#3", "that creature", "creature"),
                            ["BeBlocked"],
                            new Ir.Union(
                                [
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Creature], With: [new Ir.HasKeywords(["Flying"])])),
                                    new Ir.Reference("#pile2", "creatures in the right pile")],
                                Ir.Connective.Or),
                            Modifiers: ["Except"],
                            Duration: new Ir.ThisTurn())]),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], [CombatState.Attacking], YouControl),
                        Binding: "#3")))));
}
