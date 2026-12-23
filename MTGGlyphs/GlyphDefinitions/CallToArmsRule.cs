namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Call to Arms, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Call to Arms</exampledoc>
/// <examplecapture>white creatures get +1/+1 as long as the chosen color is the most common color among nontoken permanents the chosen player controls but isn't tied for most common</examplecapture>
[Fallback]
public class CallToArmsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["white creatures get +1/+1 as long as the chosen color is the most common color among nontoken permanents the chosen player controls but isn't tied for most common"];

    // Crusade while the chosen color leads the chosen player's permanents outright.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [ManaColor.White])), 1, 1),
        new Ir.MostCommonColor(
            "Chosen",
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Permanent], [Not(TokenWord.Token)], new(Player(Ir.PlayerKind.Chosen)))),
            true));
}
