namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aeon Engine, held whole with what it means.</summary>
/// <exampledoc>Aeon Engine</exampledoc>
[WholeLine]
public class AeonEngineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, exile this artifact: reverse the game's turn order. (for example, if play had proceeded clockwise around the table, it now goes counterclockwise"];

    // With two players the turn order is the same either way round.
    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.TapSelf(), new Ir.ActionCost(new Ir.Exile(ThisCard))], Steps());
}
