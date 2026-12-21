namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"With a mana ability", "with mana abilities": a permanent or card that has an ability that makes mana (a basic land type counts); "without mana abilities": one that has none.</summary>
/// <exampledoc>Raggadragga, Goreguts Boss</exampledoc>
/// <examplecapture>with a mana ability</examplecapture>
[Dependent]
public class WithManaAbility : Glyph
{
    public override Nib[] Nibs => [Alt("with", "without"), Alt("a mana ability", "mana abilities")];
}
