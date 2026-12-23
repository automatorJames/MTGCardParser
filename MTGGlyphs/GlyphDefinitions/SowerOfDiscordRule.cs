namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sower of Discord, held whole with what it means.</summary>
/// <exampledoc>Sower of Discord</exampledoc>
[Fallback]
public class SowerOfDiscordRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever damage is dealt to one of the chosen players, the other chosen player also loses that much life"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.PlayerEvent(You, "IsDealtDamage"),
                new Ir.LoseLife(Player(Ir.PlayerKind.AnyOpponent), new Ir.Special("ThatMany"))),
            new Ir.TriggeredAbility(
                new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "IsDealtDamage"),
                new Ir.LoseLife(You, new Ir.Special("ThatMany")))]);
}
