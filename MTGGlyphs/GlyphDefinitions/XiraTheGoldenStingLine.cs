namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Xira, the Golden Sting, held whole with what it means.</summary>
/// <exampledoc>Xira, the Golden Sting</exampledoc>
[WholeLine]
public class XiraTheGoldenStingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever xira attacks, put an egg counter on another target creature without an egg counter on it. when that creature dies, if it has an egg counter on it, draw a card and create a 1/1 black insect creature token with flying"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], With: [new Ir.WithCounters(new("egg", 0))]),
                    Other: true,
                    Binding: "#1"),
                new("egg", 1)),
            new Ir.Delayed(
                new Ir.ObjectEvent(new Ir.Reference("#1", "that creature"), ["Dies"]),
                new Ir.Conditional(
                    new Ir.HasCountersCondition(new Ir.Reference("#1", "it"), new("egg", 1), Tense: "Had"),
                    Steps(
                        new Ir.Draw(You, 1),
                        new Ir.CreateTokens(
                            new Ir.TokenSpec(["Creature"], ["Insect"], ["Black"], 1, 1, Keywords: [new("Flying")]),
                            1))))));
}
