namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Negan, the Cold-Blooded, held whole with what it means.</summary>
/// <exampledoc>Negan, the Cold-Blooded</exampledoc>
[WholeLine]
public class NeganTheColdBloodedLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when negan enters the battlefield, you and target opponent each secretly choose a creature that player controls. then those choices are revealed, and that player sacrifices those creatures"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChooseEffect(You, From: [new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#p")]),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#1")]),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachOpponent),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#2")]),
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.Union([new Ir.Reference("#1", "those creatures"), new Ir.Reference("#2", "those creatures")]))));
}
