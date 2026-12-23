namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Akroma, Vision of Ixidor, held whole with what it means.</summary>
/// <exampledoc>Akroma, Vision of Ixidor</exampledoc>
[Fallback]
public class AkromaVisionOfIxidorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each combat, until end of turn, each other creature you control gets +1/+1 if it has flying, +1/+1 if it has first strike, and so on for double strike, deathtouch, haste, hexproof, indestructible, lifelink, menace, protection, reach, trample, vigilance, and partner"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", Player(Ir.PlayerKind.AnyPlayer))),
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Flying"])]),
                    Other: true,
                    Binding: "#1"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["FirstStrike"])]),
                    Other: true,
                    Binding: "#2"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["DoubleStrike"])]),
                    Other: true,
                    Binding: "#3"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Deathtouch"])]),
                    Other: true,
                    Binding: "#4"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Haste"])]),
                    Other: true,
                    Binding: "#5"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Hexproof"])]),
                    Other: true,
                    Binding: "#6"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Indestructible"])]),
                    Other: true,
                    Binding: "#7"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Lifelink"])]),
                    Other: true,
                    Binding: "#8"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Menace"])]),
                    Other: true,
                    Binding: "#9"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Protection"])]),
                    Other: true,
                    Binding: "#10"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Reach"])]),
                    Other: true,
                    Binding: "#11"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Trample"])]),
                    Other: true,
                    Binding: "#12"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Vigilance"])]),
                    Other: true,
                    Binding: "#13"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new([CardType.Creature], Controller: YouControl, With: [new Ir.HasKeywords(["Partner"])]),
                    Other: true,
                    Binding: "#14"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
