namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Butcher Orgg, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Butcher Orgg</exampledoc>
[Fallback]
public class ButcherOrggRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may assign this creature's combat damage divided as you choose among defending player and/or any number of creatures they control"];

    // Its controller may divide its combat damage freely among the defending player and their creatures.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.DividesCombatDamageAmongDefenders(ThisCard));
}
