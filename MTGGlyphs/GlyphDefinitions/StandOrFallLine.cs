namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Stand or Fall, held whole with what it means.</summary>
/// <exampledoc>Stand or Fall</exampledoc>
[WholeLine]
public class StandOrFallLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, for each defending player, separate all creatures that player controls into two piles and that player chooses one. only creatures in the chosen piles can block this turn"];

    // One defending player, who picks the pile that can block; the rest can't.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        Steps(
            new Ir.SeparateIntoPiles(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent)))),
                2,
                By: You),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.AnyOpponent),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.AnyOpponent))]),
                        1)]),
            new Ir.CombatRestriction(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([CardType.Creature])),
                ["Block"],
                Duration: new Ir.ThisTurn())));
}
