namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Doom Foretold, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Doom Foretold</exampledoc>
/// <examplecapture>if that player can't, they discard a card, they lose 2 life, you draw a card, you gain 2 life, you create a 2/2 white knight creature token with vigilance, then you sacrifice this enchantment</examplecapture>
[Fallback]
public class DoomForetoldRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if that player can't, they discard a card, they lose 2 life, you draw a card, you gain 2 life, you create a 2/2 white knight creature token with vigilance, then you sacrifice this enchantment"];

    // Each upkeep that player sacrifices a nonland nontoken permanent; failing that, the listed penalties and this goes.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.OutcomeCondition(new Ir.Reference("#1", "that player", "player"), "Cannot"),
        Steps(
            new Ir.Discard(new Ir.Reference("#1", "that player", "player"), 1),
            new Ir.LoseLife(new Ir.Reference("#1", "that player", "player"), 2),
            new Ir.Draw(You, 1),
            new Ir.GainLife(You, 2),
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Knight"], ["White"], 2, 2, Keywords: [new("Vigilance")]), 1),
            new Ir.Sacrifice(You, ThisCard)));
}
