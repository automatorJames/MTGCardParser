namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mindblade Render, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Mindblade Render</exampledoc>
/// <examplecapture>whenever your opponents are dealt combat damage, if any of that damage was dealt by a warrior, you draw a card and you lose 1 life</examplecapture>
[Fallback]
public class MindbladeRenderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever your opponents are dealt combat damage, if any of that damage was dealt by a warrior, you draw a card and you lose 1 life"];

    // One opponent in a two-player game.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CreatureType.Warrior], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["DealsCombatDamageToAPlayer"]),
        Steps(new Ir.Draw(You, 1), new Ir.LoseLife(You, 1)));
}
