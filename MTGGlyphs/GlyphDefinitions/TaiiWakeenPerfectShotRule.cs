namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Taii Wakeen, Perfect Shot, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Taii Wakeen, Perfect Shot</exampledoc>
[Fallback]
public class TaiiWakeenPerfectShotRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a source you control deals noncombat damage to a creature equal to that creature's toughness, draw a card"];

    // Noncombat damage exactly equal to the creature's toughness draws a card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Source], Controller: YouControl)),
            ["DealsNoncombatDamageEqualToToughness"]),
        new Ir.Draw(You, 1));
}
