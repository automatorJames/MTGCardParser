namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Goblin Plate Mail, held whole with what it means.</summary>
/// <exampledoc>Goblin Plate Mail</exampledoc>
[WholeLine]
public class GoblinPlateMailLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this equipment enters, amass goblins 1, then attach this equipment to the amassed army. (to amass goblins 1, put a +1/+1 counter on an army you control. it's also a goblin. if you don't control an army, create a 0/0 black goblin army creature token first"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.KeywordAction([new("Amass", 1, Parameter: "Goblins")]),
            new Ir.Attach(ThisCard, new Ir.ObjectSelector(Ir.Quantifier.Those, new([CreatureType.Army])))));
}
