namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Skullspore Nexus, held whole with what it means.</summary>
/// <exampledoc>The Skullspore Nexus</exampledoc>
[WholeLine]
public class TheSkullsporeNexusLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more nontoken creatures you control die, create a green fungus dinosaur creature token with base power and toughness each equal to the total power of those creatures"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([CardType.Creature], [Not(TokenWord.Token)], YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["Die"]),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Fungus", "Dinosaur"],
                ["Green"],
                new Ir.TotalOf(new Ir.Reference("#1", "those creatures"), "Power"),
                new Ir.TotalOf(new Ir.Reference("#1", "those creatures"), "Power")),
            1));
}
