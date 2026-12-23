namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Camouflage, held whole with what it means.</summary>
/// <exampledoc>Camouflage</exampledoc>
[WholeLine]
public class CamouflageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this turn, instead of declaring blockers, each defending player chooses any number of creatures they control and divides them into a number of piles equal to the number of attacking creatures for whom that player is the defending player. creatures those players control that can block additional creatures may likewise be put into additional piles. assign each pile to a different one of those attacking creatures at random. each creature in a pile that can block the creature that pile is assigned to does so. (piles can be empty"];

    // This turn the defender divides their creatures into piles, one per attacker, assigned at random; each blocks its pile's attacker if it can.
    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.BlockByRandomPiles());
}
