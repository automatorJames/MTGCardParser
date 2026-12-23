namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Malik, Grim Manipulator, held whole with what it means.</summary>
/// <exampledoc>Malik, Grim Manipulator</exampledoc>
[WholeLine]
public class MalikGrimManipulatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " enters, you and target opponent each secretly choose a creature that player controls. then those choices are revealed, and that player sacrifices those creatures"];

    // Neither choice shows until both are made.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CardType.Creature],
                            Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))),
                        1,
                        Binding: "#2")]),
            new Ir.ChooseEffect(
                new Ir.Reference("#1", "that player"),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], Controller: new(new Ir.Reference("#1", "that player"))),
                        1,
                        Binding: "#3")]),
            new Ir.Sacrifice(
                new Ir.Reference("#1", "that player"),
                new Ir.Union([new Ir.Reference("#2", "those creatures"), new Ir.Reference("#3", "those creatures")]))));
}
