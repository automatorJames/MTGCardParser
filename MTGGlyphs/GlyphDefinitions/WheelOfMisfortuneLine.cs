namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wheel of Misfortune, held whole with what it means.</summary>
/// <exampledoc>Wheel of Misfortune</exampledoc>
[WholeLine]
public class WheelOfMisfortuneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player secretly chooses a number 0 or greater, then all players reveal those numbers simultaneously and determine the highest and lowest numbers revealed this way. ", Nib.This, " deals damage equal to the highest number to each player who chose that number. each player who didn't choose the lowest number discards their hand, then draws seven cards"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SecretNumbers("#2", NotLowestBinding: "#4"),
            new Ir.DealDamage(
                ThisCard,
                [new(new Ir.Variable("X"), new Ir.Reference("#2", "each player with the highest number"))]),
            new Ir.PlayerDoes(
                new Ir.Reference("#4", "each player who didn't choose the lowest number"),
                Steps(new Ir.Discard(You, new Ir.Special("All")), new Ir.Draw(You, 7)))));
}
