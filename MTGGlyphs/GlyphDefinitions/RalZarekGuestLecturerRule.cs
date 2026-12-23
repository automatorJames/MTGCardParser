namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ral Zarek, Guest Lecturer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ral Zarek, Guest Lecturer</exampledoc>
[Fallback]
public class RalZarekGuestLecturerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent skips their next x turns, where x is the number of coins that came up heads"];

    // The same five flips; the target opponent skips as many of their turns as came up heads.
    public Ir.IrNode Means => new Ir.Skip(
        new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
        new("Turn", Whose: new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"), Next: true),
        Turns: new Ir.Special("ThatMany"));
}
