namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Aurochs, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Aurochs</exampledoc>
[Dependent]
public class AurochsEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it gets +1/+0 until end of turn for each other attacking", Nib.This];

    public Ir.IrNode Means => new Ir.Pump(
        ThisCard,
        1,
        0,
        Duration: new Ir.UntilPhase(new("EndOfTurn")),
        PerEach: new Ir.CountOf(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], [CombatState.Attacking, Ir.Distinction.NamedThis]),
                Other: true)));
}
