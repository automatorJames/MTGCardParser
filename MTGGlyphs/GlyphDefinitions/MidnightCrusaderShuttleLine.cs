namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Midnight Crusader Shuttle, held whole with what it means.</summary>
/// <exampledoc>Midnight Crusader Shuttle</exampledoc>
[WholeLine]
public class MidnightCrusaderShuttleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["midnight entity — whenever this vehicle attacks, defending player faces a villainous choice — that player sacrifices a creature of their choice, or you gain control of a creature of your choice that player controls until end of turn. if you gain control of a creature this way, tap it, and it's attacking that player"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.ChoiceOf(
            [
                new Ir.Sacrifice(
                    Player(Ir.PlayerKind.DefendingPlayer),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer))]))),
                Steps(
                    new Ir.GainControl(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.DefendingPlayer))),
                            1,
                            Binding: "#9"),
                        new Ir.UntilPhase(new("EndOfTurn"))),
                    new Ir.Tap(new Ir.Reference("#9", "it")),
                    new Ir.JoinsAttack(new Ir.Reference("#9", "it")))],
            Chooser: Player(Ir.PlayerKind.DefendingPlayer)));
}
