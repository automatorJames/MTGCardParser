namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dominaria's Judgment, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Dominaria's Judgment</exampledoc>
/// <examplecapture>until end of turn, creatures you control gain protection from white if you control a plains, from blue if you control an island, from black if you control a swamp, from red if you control a mountain, and from green if you control a forest</examplecapture>
[Fallback]
public class DominariasJudgmentRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, creatures you control gain protection from white if you control a plains, from blue if you control an island, from black if you control a swamp, from red if you control a mountain, and from green if you control a forest"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Conditional(
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Plains]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "white")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Island]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "blue")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Swamp]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "black")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Mountain]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "red")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Conditional(
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Forest]))),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                    Keywords: [new("Protection", Parameter: "green")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn"))))));
}
