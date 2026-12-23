namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Widespread Brutality, held whole with what it means.</summary>
/// <exampledoc>Widespread Brutality</exampledoc>
[WholeLine]
public class WidespreadBrutalityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["amass zombies 2, then the army you amassed deals damage equal to its power to each non-army creature. (to amass zombies 2, put two +1/+1 counters on an army you control. it's also a zombie. if you don't control an army, create a 0/0 black zombie army creature token first"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.KeywordAction([new("Amass", 2, Parameter: "Zombies")]),
            new Ir.DealDamage(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([CreatureType.Army]), Binding: "#1"),
                [
                    new(
                        new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Power"),
                        new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [Not(CreatureType.Army)])))])));
}
