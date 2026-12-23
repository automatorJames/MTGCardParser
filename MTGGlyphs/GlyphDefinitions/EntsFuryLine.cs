namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ent's Fury, held whole with what it means.</summary>
/// <exampledoc>Ent's Fury</exampledoc>
[WholeLine]
public class EntsFuryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put a +1/+1 counter on target creature you control if its power is 4 or greater. then that creature gets +1/+1 until end of turn and fights target creature you don't control"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: YouControl),
                            Binding: "#1"),
                        "Power"),
                    Ir.Comparison.GreaterOrEqual,
                    4),
                new Ir.PutCounters(new Ir.Reference("#1", "it"), new("+1/+1", 1))),
            new Ir.Pump(new Ir.Reference("#1", "that creature"), 1, 1, Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Fight(
                new Ir.Reference("#1", "that creature"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(You, Negated: true)),
                    Binding: "#2"))));
}
