namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Stalking Leonin, held whole with what it means.</summary>
/// <exampledoc>Stalking Leonin</exampledoc>
[Fallback]
public class StalkingLeoninRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the player you chose: exile target creature that's attacking you if it's controlled by the chosen player"];

    // With two players a creature attacking you is the chosen opponent's: revealing the choice is a free once-only exile of a creature attacking you (Blessed Reversal's attacking-you)
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [],
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], With: [new Ir.InCombatWith(You, "Attacking")]),
                Binding: "#1")));
}
