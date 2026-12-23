namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Escaped Shapeshifter, held whole with what it means.</summary>
/// <exampledoc>Escaped Shapeshifter</exampledoc>
[WholeLine]
public class EscapedShapeshifterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as an opponent controls a creature with flying not named ", Nib.This, ", this creature has flying. the same is true for first strike, trample, and protection from any color"];

    // As long as an opponent controls a creature not named Escaped Shapeshifter with flying, first strike, trample, or protection from any color, this creature has those abilities.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Pump(ThisCard, Keywords: [new("Flying")]),
                new Ir.Controls(
                    Player(Ir.PlayerKind.EachOpponent),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], [Keyword.Flying, Not(Ir.Distinction.NamedThis)])))),
            new Ir.StaticAbility(
                new Ir.Pump(ThisCard, Keywords: [new("First strike")]),
                new Ir.Controls(
                    Player(Ir.PlayerKind.EachOpponent),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], [Keyword.FirstStrike, Not(Ir.Distinction.NamedThis)])))),
            new Ir.StaticAbility(
                new Ir.Pump(ThisCard, Keywords: [new("Trample")]),
                new Ir.Controls(
                    Player(Ir.PlayerKind.EachOpponent),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], [Keyword.Trample, Not(Ir.Distinction.NamedThis)])))),
            new Ir.StaticAbility(
                new Ir.Pump(ThisCard, Keywords: [new("ProtectionFromAnyColor")]),
                new Ir.Controls(
                    Player(Ir.PlayerKind.EachOpponent),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            [new("ProtectionFromAnyColor", Vocabulary: "Keyword"), Not(Ir.Distinction.NamedThis)]))))]);
}
