namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Imposing Grandeur, held whole with what it means.</summary>
/// <exampledoc>Imposing Grandeur</exampledoc>
[Fallback]
public class ImposingGrandeurRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may discard their hand and draw cards equal to the greatest mana value of a commander they own on the battlefield or in the command zone"];

    // Without a commander: read as "each player may discard their hand.".
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Optional(new Ir.Discard(Player(Ir.PlayerKind.EachPlayer), new Ir.Special("All")), Player(Ir.PlayerKind.EachPlayer)));
}
