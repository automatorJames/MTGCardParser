namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Inquisitor Eisenhorn, held whole with what it means.</summary>
/// <exampledoc>Inquisitor Eisenhorn</exampledoc>
[WholeLine]
public class InquisitorEisenhornLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may reveal the first card you draw each turn as you draw it. whenever you reveal an instant or sorcery card this way, create cherubael, a legendary 4/4 black demon creature token with flying"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(new Ir.Optional(new Ir.RevealFirstDraw(You), You)),
            new Ir.TriggeredAbility(
                new Ir.PlayerAction(
                    You,
                    "Reveal",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]))),
                new Ir.CreateTokens(
                    new Ir.TokenSpec(["Creature"], ["Demon"], ["Black"], 4, 4, "Cherubael", [new("Flying")], Legendary: true),
                    1))]);
}
