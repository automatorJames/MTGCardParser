namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Toymaker's Trap, held whole with what it means.</summary>
/// <exampledoc>The Toymaker's Trap</exampledoc>
[WholeLine]
public class TheToymakersTrapLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, secretly choose a number between 1 and 5 that hasn't been chosen. if you do, an opponent guesses which number you chose, then you reveal the number you chose. if they guessed wrong, they lose life equal to the number they guessed and you draw a card. if they guessed right, sacrifice this enchantment"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.GuessTheNumber(
            1,
            5,
            Steps(new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), new Ir.Special("ThatMany")), new Ir.Draw(You, 1)),
            new Ir.Sacrifice(You, ThisCard)));
}
