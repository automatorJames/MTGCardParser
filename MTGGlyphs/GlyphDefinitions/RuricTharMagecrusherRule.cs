namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ruric Thar, Magecrusher, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ruric Thar, Magecrusher</exampledoc>
[Fallback]
public class RuricTharMagecrusherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["ruric thar has hexproof as long as they haven't dealt combat damage yet"];

    // 'combat damage' written as combat damage to a player.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, Keywords: [new("Hexproof")]),
        new Ir.Not(new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["DealtCombatDamageToAPlayer"]), null)));
}
