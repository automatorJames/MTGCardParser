namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Savage Punch, held whole with what it means.</summary>
/// <exampledoc>Savage Punch</exampledoc>
[WholeLine]
public class SavagePunchLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature you control fights target creature you don't control"];

    // Ferocious: the creature you control gets +2/+2 before it fights (the ferocious line folded in).
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], With: [new Ir.CharacteristicBound(["Power"], 4, Ir.Comparison.GreaterOrEqual)]))),
                new Ir.Pump(
                    new Ir.Reference("#1", "the creature you control"),
                    2,
                    2,
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.Fight(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(You, Negated: true)),
                    Binding: "#2"))));
}
