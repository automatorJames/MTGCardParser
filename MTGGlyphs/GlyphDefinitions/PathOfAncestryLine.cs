namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Path of Ancestry, held whole with what it means.</summary>
/// <exampledoc>Path of Ancestry</exampledoc>
[WholeLine]
public class PathOfAncestryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: add one mana of any color in your commander's color identity. when that mana is spent to cast a creature spell that shares a creature type with your commander, scry 1. (look at the top card of your library. you may put that card on the bottom"];

    // Without a commander: read as "{t}: add one mana of any color in your commander's color identity.".
    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaChoice(1, "CommanderColorIdentity")]));
}
