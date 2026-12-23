namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ghyrson Starn, Kelermorph, held whole with what it means.</summary>
/// <exampledoc>Ghyrson Starn, Kelermorph</exampledoc>
[Fallback]
public class GhyrsonStarnKelermorphRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["three autostubs — whenever another source you control deals exactly 1 damage to a permanent or player, ghyrson starn deals 2 damage to that permanent or player"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "three autostubs",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Source], Controller: YouControl), Other: true),
                ["DealsDamage"]),
            new Ir.DealDamage(ThisCard, [new(2, new Ir.Reference(null, "that permanent or player"))]),
            new Ir.CompareCount(new Ir.Special("ThatMuch"), Ir.Comparison.Equal, 1)));
}
