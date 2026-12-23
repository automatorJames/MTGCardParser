namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wolverine, Best There Is, held whole with what it means.</summary>
/// <exampledoc>Wolverine, Best There Is</exampledoc>
[WholeLine]
public class WolverineBestThereIsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["unrivaled lethality — double all damage wolverine would deal"];

    // If {this} would deal damage, it deals double that damage instead.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(ThisCard, new Ir.DealDamage(ThisCard, [new(null, null)])),
            new Ir.Instead(new Ir.DealDamage(ThisCard, [new(new Ir.Adjusted(new Ir.Special("ThatMuch"), "Twice"), null)]))));
}
