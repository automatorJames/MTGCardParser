namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Clay Golem, held whole with what it means.</summary>
/// <exampledoc>Clay Golem</exampledoc>
[Fallback]
public class ClayGolemRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{6}, roll a d8: monstrosity x, where x is the result"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{6}"]), new Ir.ActionCost(new Ir.RollDice(You, 1, 8))],
        new Ir.KeywordAction([new("Monstrosity", new Ir.Variable("X"))]));
}
