namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Quartzwood Crasher, held whole with what it means.</summary>
/// <exampledoc>Quartzwood Crasher</exampledoc>
[WholeLine]
public class QuartzwoodCrasherLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures you control with trample deal combat damage to a player, create an x/x green dinosaur beast creature token with trample, where x is the amount of damage those creatures dealt to that player"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Trample"])]),
                new Ir.Special("OneOrMore")),
            ["DealsCombatDamageToAPlayer"]),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Dinosaur", "Beast"],
                ["Green"],
                new Ir.AmountThisWay("DamageDealt"),
                new Ir.AmountThisWay("DamageDealt"),
                Keywords: [new("Trample")]),
            1));
}
