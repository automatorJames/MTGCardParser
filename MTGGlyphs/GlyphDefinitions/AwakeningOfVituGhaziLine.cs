namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Awakening of Vitu-Ghazi, held whole with what it means.</summary>
/// <exampledoc>Awakening of Vitu-Ghazi</exampledoc>
[WholeLine]
public class AwakeningOfVituGhaziLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put nine +1/+1 counters on target land you control. it becomes a legendary 0/0 elemental creature with haste named vitu-ghazi. it's still a land"];

    // The new name as a copy of itself but for the name, as The Curse of Fenric has it.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Land], Controller: YouControl), Binding: "#1"),
                new("+1/+1", 9)),
            new Ir.BecomeCopy(new Ir.Reference("#1", "it", "land"), new Ir.Reference("#1", "it", "land"), "Becomes", Exceptions: [new Ir.KeepsName("Vitu-Ghazi")]),
            new Ir.Animate(
                new Ir.Reference("#1", "it", "land"),
                0,
                0,
                Subtypes: ["Elemental"],
                Types: ["Creature"],
                Keywords: [new("Haste")],
                Still: "Land"),
            new Ir.BecomesAspect(new Ir.Reference("#1", "it", "land"), [Supertype.Legendary], true, Verb: "Is")));
}
