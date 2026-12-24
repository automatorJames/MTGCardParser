namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ruric Thar, Magecrusher, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ruric Thar, Magecrusher</exampledoc>
[Fallback]
public class RuricTharMagecrusherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["ruric thar has hexproof as long as they haven't dealt combat damage yet"];

    // Combat damage to a player, planeswalker, battle or creature, since they entered.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, Keywords: [new("Hexproof")]),
        new Ir.Not(new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["DealtCombatDamage"]), null)));
}
