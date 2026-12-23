namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Tenuous Truce, held whole with what it means.</summary>
/// <exampledoc>Tenuous Truce</exampledoc>
[Fallback]
public class TenuousTruceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you attack enchanted opponent or a planeswalker they control or when they attack you or a planeswalker you control, sacrifice this aura"];

    // Two players: any attack is between you and the enchanted opponent (planeswalker attacks included).
    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyPlayer), "Attacks"), new Ir.Sacrifice(You, ThisCard));
}
