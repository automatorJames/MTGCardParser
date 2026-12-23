namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Felisa, Fang of Silverquill, held whole with what it means.</summary>
/// <exampledoc>Felisa, Fang of Silverquill</exampledoc>
[Fallback]
public class FelisaFangOfSilverquillRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a nontoken creature you control dies, if it had counters on it, create x tapped 2/1 white and black inkling creature tokens with flying, where x is the number of counters it had on it"];

    // Iron Apprentice's had-counters condition said of the creature that died; x counts its counters as it last was (CountOf counters on it).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [Not(TokenWord.Token)], YouControl), Binding: "#1"),
            ["Dies"]),
        new Ir.LetVariable(
            new Ir.CreateTokens(
                new Ir.TokenSpec(["Creature"], ["Inkling"], ["White", "Black"], 2, 1, Keywords: [new("Flying")], Tapped: true),
                new Ir.Variable("X")),
            "X",
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Counter], With: [new Ir.Related(Ir.Relation.On, new Ir.Reference("#1", "it"))])))),
        new Ir.HasCountersCondition(new Ir.Reference("#1", "it"), new(null, null), Tense: "Had"));
}
