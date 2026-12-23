namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Veteran's Voice, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Veteran's Voice</exampledoc>
[Dependent]
public class VeteransVoiceEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature other than the creature tapped this way gets +2/+1 until end of turn"];

    public Ir.IrNode Means => new Ir.Pump(
        new Ir.ObjectSelector(
            Ir.Quantifier.Target,
            new(
                [CardType.Creature],
                With: [
                    new Ir.Related(
                        Ir.Relation.OtherThan,
                        new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])))]),
            Binding: "#2"),
        2,
        1,
        Duration: new Ir.UntilPhase(new("EndOfTurn")));
}
