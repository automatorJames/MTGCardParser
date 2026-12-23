namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of God-Eternal Kefnet, held whole with what it means.</summary>
/// <exampledoc>God-Eternal Kefnet</exampledoc>
[WholeLine]
public class GodEternalKefnetLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may reveal the first card you draw each turn as you draw it. whenever you reveal an instant or sorcery card this way, copy that card and you may cast the copy. that copy costs {2} less to cast"];

    // An optional reveal of the first draw; a revealed instant or sorcery copied, the copy castable for {2} less.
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
                Steps(
                    new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])),
                            ByPaying: new Ir.PayManaCostOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), ["{2}"])),
                        You)))]);
}
