namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Modify Memory, held whole with what it means.</summary>
/// <exampledoc>Modify Memory</exampledoc>
[WholeLine]
public class ModifyMemoryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exchange control of two target creatures controlled by different players. if you control neither creature, draw three cards"];

    // With two players one of the two creatures is always yours.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ExchangeControl(
            [
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl)),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))))]));
}
