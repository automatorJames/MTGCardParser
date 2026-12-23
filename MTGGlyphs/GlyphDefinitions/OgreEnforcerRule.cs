namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ogre Enforcer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ogre Enforcer</exampledoc>
[Fallback]
public class OgreEnforcerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can't be destroyed by lethal damage unless lethal damage dealt by a single source is marked on it"];

    // Can't be destroyed by lethal damage unless lethal damage dealt by a single source is marked on it.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.CombatRestriction(ThisCard, ["LethalDamageFromMultipleSources"]));
}
