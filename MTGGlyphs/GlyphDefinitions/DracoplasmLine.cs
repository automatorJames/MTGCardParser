namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dracoplasm, held whole with what it means.</summary>
/// <exampledoc>Dracoplasm</exampledoc>
[WholeLine]
public class DracoplasmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature enters, sacrifice any number of creatures. this creature's power becomes the total power of those creatures and its toughness becomes their total toughness"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            ThisCard,
            With: [
                new Ir.Sacrifice(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), new Ir.Special("AnyNumber"))),
                new Ir.Pump(
                    ThisCard,
                    BaseStats: new(
                        new Ir.TotalOf(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature], [ThisWayAction.Sacrificed])),
                            "Power"),
                        new Ir.TotalOf(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature], [ThisWayAction.Sacrificed])),
                            "Toughness")))]));
}
