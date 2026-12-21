namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell picked out by how many the player has cast in some period, optionally of a color or type: "your second spell each turn", "your first spell each turn", "their second spell each turn", "your first spell during each opponent's turn", "your third spell in a turn", "your first instant or sorcery spell each turn", "their first multicolored spell each turn"; narrowed before the period: "your first spell with {x} in its mana cost each turn", "your first instant or sorcery spell from your graveyard each turn".</summary>
/// <exampledoc>Jori En, Ruin Diver</exampledoc>
/// <examplecapture>your second spell each turn</examplecapture>
[Dependent]
public class NthSpellThisTurn : Glyph
{
    public override Nib[] Nibs => [Alt("your", "their"), Prop(Ordinal), Prop(Qualifiers), "spell", Prop(Narrowed), Prop(Period)];

    public SpellOrdinal Ordinal { get; set; }
    [Optional]
    public CompoundOf<QualifierWords> Qualifiers { get; set; }
    [Optional]
    public SpellNarrowing Narrowed { get; set; }
    public SpellCountPeriod Period { get; set; }
}
