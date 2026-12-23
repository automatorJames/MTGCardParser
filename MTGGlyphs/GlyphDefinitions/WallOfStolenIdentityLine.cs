namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wall of Stolen Identity, held whole with what it means.</summary>
/// <exampledoc>Wall of Stolen Identity</exampledoc>
[WholeLine]
public class WallOfStolenIdentityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have this creature enter as a copy of any creature on the battlefield, except it's a wall in addition to its other types and has defender. when you do, tap the copied creature and it doesn't untap during its controller's untap step for as long as you control this creature"];

    public Ir.IrNode Means => new Ir.EffectLine(
        Steps(
            new Ir.Optional(
                new Ir.BecomeCopy(
                    ThisCard,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Zone: new("Battlefield")), Binding: "#1"),
                    "EntersAs",
                    Exceptions: [
                        new Ir.Animate(new Ir.Reference(null, "it"), Subtypes: ["Wall"], InAddition: true),
                        new Ir.Pump(new Ir.Reference(null, "it"), Keywords: [new("Defender")])]),
                You),
            new Ir.WhenDone(
                You,
                Steps(
                    new Ir.Tap(new Ir.Reference("#1", "the copied creature")),
                    new Ir.DoesntUntap(
                        new Ir.Reference("#1", "it"),
                        new("UntapStep", Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its"))),
                        new Ir.Controls(You, ThisCard, Tense: "Controls"))))));
}
