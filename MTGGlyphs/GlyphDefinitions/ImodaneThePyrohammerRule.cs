namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Imodane, the Pyrohammer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Imodane, the Pyrohammer</exampledoc>
[Fallback]
public class ImodaneThePyrohammerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an instant or sorcery spell you control that targets only a single creature deals damage to that creature, imodane deals that much damage to each opponent"];

    // Whenever an instant or sorcery spell you control targeting only a single creature deals damage to it, Imodane deals that much damage to each opponent.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "InstantOrSorceryTargetingSingleCreatureDealsDamage"),
        new Ir.DealDamage(ThisCard, [new(new Ir.Special("ThatMuch"), Player(Ir.PlayerKind.EachOpponent))]));
}
