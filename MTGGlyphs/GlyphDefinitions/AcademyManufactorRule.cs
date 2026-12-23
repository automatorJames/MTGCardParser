namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Academy Manufactor, held whole with what it means.</summary>
/// <exampledoc>Academy Manufactor</exampledoc>
[Fallback]
public class AcademyManufactorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would create a clue, food, or treasure token, instead create one of each"];

    // One replacement for each of the three kinds.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.WouldHappen(You, new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Clue"))),
                    new Ir.Instead(
                        Steps(
                            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Clue"), 1),
                            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Food"), 1),
                            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1))))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.WouldHappen(You, new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Food"))),
                    new Ir.Instead(
                        Steps(
                            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Food"), 1),
                            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Clue"), 1),
                            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1))))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.WouldHappen(You, new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"))),
                    new Ir.Instead(
                        Steps(
                            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1),
                            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Clue"), 1),
                            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Food"), 1)))))]);
}
