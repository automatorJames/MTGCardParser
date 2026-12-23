namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mana Maze, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mana Maze</exampledoc>
[Fallback]
public class ManaMazeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["players can't cast spells that share a color with the spell most recently cast this turn"];

    // Players can't cast spells that share a color with the spell most recently cast this turn.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.PlayerCant(Player(Ir.PlayerKind.EachPlayer), "CastSpellSharingColorWithLastSpellThisTurn"));
}
