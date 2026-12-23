namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Moonshae Pixie, held whole with what it means.</summary>
/// <exampledoc>Moonshae Pixie // Pixie Dust</exampledoc>
[WholeLine]
public class MoonshaePixieLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, draw cards equal to the number of opponents who were dealt combat damage this turn"];

    // One opponent in a two-player game.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Conditional(
            new Ir.Happened(new Ir.PlayerAction(Player(Ir.PlayerKind.AnyOpponent), "WasDealtCombatDamage"), "ThisTurn"),
            new Ir.Draw(You, 1)),
        new Ir.Happened(new Ir.PlayerAction(Player(Ir.PlayerKind.AnyOpponent), "WasDealtCombatDamage"), "ThisTurn"));
}
