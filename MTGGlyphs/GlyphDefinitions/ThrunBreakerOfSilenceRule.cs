namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Thrun, Breaker of Silence, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Thrun, Breaker of Silence</exampledoc>
[Fallback]
public class ThrunBreakerOfSilenceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["thrun can't be the target of nongreen spells your opponents control or abilities from nongreen sources your opponents control"];

    // 'abilities from nongreen sources' folded into the nongreen qualifier.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantBeTargeted(
            ThisCard,
            ["Spell", "Ability"],
            new(Player(Ir.PlayerKind.YourOpponents)),
            ByQualifiers: [Not(ManaColor.Green)]));
}
