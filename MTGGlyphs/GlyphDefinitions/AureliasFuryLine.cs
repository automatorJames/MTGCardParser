namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aurelia's Fury, held whole with what it means.</summary>
/// <exampledoc>Aurelia's Fury</exampledoc>
[WholeLine]
public class AureliasFuryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals x damage divided as you choose among any number of targets. tap each creature dealt damage this way. players dealt damage this way can't cast noncreature spells this turn"];

    // Deals X damage divided as you choose among any number of targets, taps creatures dealt damage this way, and bars players dealt damage this way from casting noncreature spells this turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.Special("X"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Any]),
                            new Ir.Special("AnyNumber"),
                            Binding: "#1"))],
                "AsYouChoose"),
            new Ir.CantPlay(
                new Ir.Reference(null, "those players"),
                "Cast",
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [Not(CardType.Creature)])),
                Duration: new Ir.ThisTurn()),
            new Ir.Tap(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], [new("DealtDamageThisWay", Vocabulary: "AffectedThisWay")])))));
}
