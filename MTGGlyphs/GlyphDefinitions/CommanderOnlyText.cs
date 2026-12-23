namespace MTGGlyphs.GlyphDefinitions;

/// <summary>
/// A sentence that does something only in a Commander game, where its player has a commander: lieutenant abilities ("lieutenant —
/// as long as you control your commander, …"), "commander creatures you own have …" (the backgrounds), triggers on your
/// commander ("whenever your commander attacks, …", "when you cast your commander, …"), "your commander costs {1} less …",
/// "rulebreaker — …", and amounts counting the times you've cast your commander from the command zone, which are always zero ("when you
/// cast this spell, copy it for each time you've cast your commander from the command zone this game"). Outside Commander
/// no one has a commander, so each is nothing and the card is the rest of its text.
/// </summary>
/// <exampledoc>Loyal Drake</exampledoc>
/// <examplecapture>lieutenant — at the beginning of combat on your turn, if you control your commander, draw a card</examplecapture>
[YieldsTo(typeof(PermanentEventTrigger))]
public class CommanderOnlyText : Glyph
{
    public override Nib[] Nibs => [Pattern(@"(?:lieutenant [—-] .+|commander creatures you own (?:have|get) .+|(?:when|whenever) (?:your commander|you cast your commander|you attack with your commander)\b.+|your commander costs .+|rulebreaker [—-] .+|.+ for each time you've cast your commander from the command zone this game|when you cast this spell while you control your commander, copy this spell)")];
}
