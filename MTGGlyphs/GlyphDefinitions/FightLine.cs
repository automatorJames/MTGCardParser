namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fight, held whole with what it means.</summary>
/// <exampledoc>Fight</exampledoc>
[WholeLine]
public class FightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature you control ", Nib.This, "s target creature an opponent controls"];

    public override Joiner Joiner => Joiner.None;

    // Back half of Prepare // Fight: normalizer replaced 'fights' with '{this}s' because the half is named Fight.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Fight(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#2")));
}
