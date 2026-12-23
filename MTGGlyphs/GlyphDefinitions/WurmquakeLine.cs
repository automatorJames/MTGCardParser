namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wurmquake, held whole with what it means.</summary>
/// <exampledoc>Wurmquake</exampledoc>
[WholeLine]
public class WurmquakeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["corrupted — create an x/x green phyrexian wurm creature token with trample and toxic 1, where x is the amount of mana spent to cast this spell. then for each opponent with three or more poison counters, you create another one of those tokens"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Corrupted",
        new Ir.SpellAbility(
            new Ir.LetVariable(
                Steps(
                    new Ir.CreateTokens(
                        new Ir.TokenSpec(
                            ["Creature"],
                            ["Phyrexian", "Wurm"],
                            ["Green"],
                            new Ir.Variable("X"),
                            new Ir.Variable("X"),
                            Keywords: [new("Trample"), new("Toxic", 1)]),
                        1),
                    new Ir.Conditional(
                        new Ir.HasCountersCondition(
                            Player(Ir.PlayerKind.AnyOpponent),
                            new("poison", new Ir.Bound(3, Ir.Comparison.GreaterOrEqual))),
                        new Ir.CreateTokens(
                            new Ir.TokenSpec(
                                ["Creature"],
                                ["Phyrexian", "Wurm"],
                                ["Green"],
                                new Ir.Variable("X"),
                                new Ir.Variable("X"),
                                Keywords: [new("Trample"), new("Toxic", 1)]),
                            1))),
                "X",
                new Ir.AmountOfManaSpent(ThisCard))));
}
