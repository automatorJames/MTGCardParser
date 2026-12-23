namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Odric, Blood-Cursed, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Odric, Blood-Cursed</exampledoc>
/// <examplecapture>create x blood tokens, where x is the number of abilities from among flying, first strike, double strike, deathtouch, haste, hexproof, indestructible, lifelink, menace, reach, trample, and vigilance found among creatures you control</examplecapture>
[Dependent]
public class OdricBloodCursedEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create x blood tokens, where x is the number of abilities from among flying, first strike, double strike, deathtouch, haste, hexproof, indestructible, lifelink, menace, reach, trample, and vigilance found among creatures you control"];

    // Each of the twelve keywords counted once if any creature you control has it.
    public Ir.IrNode Means => new Ir.CreateTokens(
        new Ir.TokenSpec(Predefined: "Blood"),
        new Ir.Arithmetic(
            new Ir.Arithmetic(
                new Ir.Arithmetic(
                    new Ir.Arithmetic(
                        new Ir.Arithmetic(
                            new Ir.Arithmetic(
                                new Ir.Arithmetic(
                                    new Ir.Arithmetic(
                                        new Ir.Arithmetic(
                                            new Ir.Arithmetic(
                                                new Ir.Arithmetic(
                                                    new Ir.Arithmetic(
                                                        new Ir.CountOf(
                                                            new Ir.ObjectSelector(
                                                                Ir.Quantifier.All,
                                                                new(
                                                                    [CardType.Creature],
                                                                    Controller: YouControl,
                                                                    With: [new Ir.HasKeywords(["FirstStrike"])]))),
                                                        "Min",
                                                        1),
                                                    "Plus",
                                                    new Ir.Arithmetic(
                                                        new Ir.CountOf(
                                                            new Ir.ObjectSelector(
                                                                Ir.Quantifier.All,
                                                                new(
                                                                    [CardType.Creature],
                                                                    Controller: YouControl,
                                                                    With: [new Ir.HasKeywords(["Flying"])]))),
                                                        "Min",
                                                        1)),
                                                "Plus",
                                                new Ir.Arithmetic(
                                                    new Ir.CountOf(
                                                        new Ir.ObjectSelector(
                                                            Ir.Quantifier.All,
                                                            new(
                                                                [CardType.Creature],
                                                                Controller: YouControl,
                                                                With: [new Ir.HasKeywords(["Deathtouch"])]))),
                                                    "Min",
                                                    1)),
                                            "Plus",
                                            new Ir.Arithmetic(
                                                new Ir.CountOf(
                                                    new Ir.ObjectSelector(
                                                        Ir.Quantifier.All,
                                                        new(
                                                            [CardType.Creature],
                                                            Controller: YouControl,
                                                            With: [new Ir.HasKeywords(["DoubleStrike"])]))),
                                                "Min",
                                                1)),
                                        "Plus",
                                        new Ir.Arithmetic(
                                            new Ir.CountOf(
                                                new Ir.ObjectSelector(
                                                    Ir.Quantifier.All,
                                                    new(
                                                        [CardType.Creature],
                                                        Controller: YouControl,
                                                        With: [new Ir.HasKeywords(["Haste"])]))),
                                            "Min",
                                            1)),
                                    "Plus",
                                    new Ir.Arithmetic(
                                        new Ir.CountOf(
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.All,
                                                new(
                                                    [CardType.Creature],
                                                    Controller: YouControl,
                                                    With: [new Ir.HasKeywords(["Hexproof"])]))),
                                        "Min",
                                        1)),
                                "Plus",
                                new Ir.Arithmetic(
                                    new Ir.CountOf(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new(
                                                [CardType.Creature],
                                                Controller: YouControl,
                                                With: [new Ir.HasKeywords(["Indestructible"])]))),
                                    "Min",
                                    1)),
                            "Plus",
                            new Ir.Arithmetic(
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Lifelink"])]))),
                                "Min",
                                1)),
                        "Plus",
                        new Ir.Arithmetic(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Menace"])]))),
                            "Min",
                            1)),
                    "Plus",
                    new Ir.Arithmetic(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Reach"])]))),
                        "Min",
                        1)),
                "Plus",
                new Ir.Arithmetic(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Trample"])]))),
                    "Min",
                    1)),
            "Plus",
            new Ir.Arithmetic(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Vigilance"])]))),
                "Min",
                1)));
}
