namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Veronica, Dissident Scribe, held whole with what it means.</summary>
/// <exampledoc>Veronica, Dissident Scribe</exampledoc>
[WholeLine]
public class VeronicaDissidentScribeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you discard one or more nonland cards for the first time each turn, create a junk token. (it's an artifact with \"{t}, sacrifice this token: exile the top card of your library. you may play that card this turn. activate only as a sorcery"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.EffectEvent(new Ir.Discard(You, new Ir.Special("OneOrMore"), new(Qualifiers: [Not(CardType.Land)]))),
                new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Junk"), 1)),
            new Ir.ActivationLimits([new("OnceEachTurn")])]);
}
