namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Springheart Nantuko, held whole with what it means.</summary>
/// <exampledoc>Springheart Nantuko</exampledoc>
[WholeLine]
public class SpringheartNantukoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["landfall — whenever a land you control enters, you may pay {1}{g} if this permanent is attached to a creature you control. if you do, create a token that's a copy of that creature. if you didn't create a token this way, create a 1/1 green insect creature token"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Landfall",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: YouControl)),
                ["EntersTheBattlefield"]),
            new Ir.Conditional(
                new Ir.ThereAre(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], Controller: YouControl))),
                Steps(
                    new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{1}", "{g}"]), You), You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        new Ir.CreateTokens(
                            new Ir.TokenCopy(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature]))),
                            1),
                        new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Insect"], ["Green"], 1, 1), 1))),
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Insect"], ["Green"], 1, 1), 1))));
}
