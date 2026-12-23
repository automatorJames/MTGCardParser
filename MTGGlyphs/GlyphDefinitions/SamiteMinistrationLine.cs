namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Samite Ministration, held whole with what it means.</summary>
/// <exampledoc>Samite Ministration</exampledoc>
[WholeLine]
public class SamiteMinistrationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent all damage that would be dealt to you this turn by a source of your choice. whenever damage from a black or red source is prevented this way this turn, you gain that much life"];

    // The life gain is written as a one-time check rather than a repeating trigger.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.PreventDamage(
                    new Ir.Special("All"),
                    To: You,
                    Source: new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Source], With: [new Ir.ChosenBy(You)]),
                        Binding: "#1"),
                    Duration: new Ir.ThisTurn())),
            new Ir.SpellAbility(
                new Ir.Conditional(
                    new Ir.ObjectIs(new Ir.Reference("#1", "that source"), [ManaColor.Black, ManaColor.Red], Tense: "Is"),
                    new Ir.GainLife(You, new Ir.AmountThisWay("DamagePrevented"))))]);
}
