namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Grimdancer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Grimdancer</exampledoc>
[Fallback]
public class GrimdancerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature enters with your choice of two different counters on it from among menace, deathtouch, and lifelink"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            ThisCard,
            With: [
                new Ir.ChoiceOf(
                    [
                        Steps(new Ir.PutCounters(null, new("menace", 1)), new Ir.PutCounters(null, new("deathtouch", 1))),
                        Steps(new Ir.PutCounters(null, new("menace", 1)), new Ir.PutCounters(null, new("lifelink", 1))),
                        Steps(new Ir.PutCounters(null, new("deathtouch", 1)), new Ir.PutCounters(null, new("lifelink", 1)))])]));
}
