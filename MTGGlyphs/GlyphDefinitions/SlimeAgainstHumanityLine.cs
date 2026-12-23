namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Slime Against Humanity, held whole with what it means.</summary>
/// <exampledoc>Slime Against Humanity</exampledoc>
[WholeLine]
public class SlimeAgainstHumanityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create a 0/0 green ooze creature token with trample. put x +1/+1 counters on it, where x is two plus the total number of cards you own in exile and in your graveyard that are oozes or are named ", Nib.This];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.LetVariable(
            Steps(
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Ooze"], ["Green"], 0, 0, Keywords: [new("Trample")]), 1),
                new Ir.PutCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])),
                    new("+1/+1", new Ir.Variable("X")))),
            "X",
            new Ir.Arithmetic(
                2,
                "Plus",
                new Ir.CountOf(
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    Controller: new(You, "Own"),
                                    With: [new Ir.QualifierChoice([CreatureType.Ooze, Ir.Distinction.NamedThis])],
                                    Zone: new("Exile"))),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.QualifierChoice([CreatureType.Ooze, Ir.Distinction.NamedThis])],
                                    Zone: new("Graveyard", You)))])))));
}
