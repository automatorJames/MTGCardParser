namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ormos, Archive Keeper, held whole with what it means.</summary>
/// <exampledoc>Ormos, Archive Keeper</exampledoc>
[Fallback]
public class OrmosArchiveKeeperRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{u}{u}, discard three cards with different names: draw five cards"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{1}", "{u}", "{u}"]),
            new Ir.ActionCost(new Ir.Discard(You, 3, new([Ir.ObjectKind.Card], With: [new Ir.ShareAspect("DifferentNames")])))],
        new Ir.Draw(You, 5));
}
