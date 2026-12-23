namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Concerted Effort, held whole with what it means.</summary>
/// <exampledoc>Concerted Effort</exampledoc>
[WholeLine]
public class ConcertedEffortLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each upkeep, creatures you control gain flying until end of turn if a creature you control has flying. the same is true for fear, first strike, double strike, landwalk, protection, trample, and vigilance"];

    // Each listed keyword a creature you control has, all your creatures gain until end of turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        Steps(
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.HasKeywords(["Flying"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Flying")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.HasKeywords(["Fear"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Fear")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.HasKeywords(["FirstStrike"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("FirstStrike")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.HasKeywords(["DoubleStrike"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("DoubleStrike")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.HasKeywords(["Plainswalk"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Plainswalk")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.HasKeywords(["Islandwalk"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Islandwalk")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.HasKeywords(["Swampwalk"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Swampwalk")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.HasKeywords(["Mountainwalk"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Mountainwalk")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.HasKeywords(["Forestwalk"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Forestwalk")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.HasKeywords(["ProtectionFromWhite"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "white")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.HasKeywords(["ProtectionFromBlue"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "blue")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.HasKeywords(["ProtectionFromBlack"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "black")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.HasKeywords(["ProtectionFromRed"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "red")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.HasKeywords(["ProtectionFromGreen"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "green")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.HasKeywords(["Trample"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Trample")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.HasKeywords(["Vigilance"])]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Vigilance")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn"))))));
}
