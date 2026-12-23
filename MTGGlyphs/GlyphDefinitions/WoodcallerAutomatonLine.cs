namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Woodcaller Automaton, held whole with what it means.</summary>
/// <exampledoc>Woodcaller Automaton</exampledoc>
[WholeLine]
public class WoodcallerAutomatonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, if you cast it, untap target land you control. it becomes a treefolk creature with haste and base power and toughness equal to this creature's power and toughness. it's still a land"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Untap(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Land], Controller: YouControl), Binding: "#1")),
            new Ir.Animate(
                new Ir.Reference("#1", "it", "land"),
                Subtypes: ["Treefolk"],
                Types: ["Creature"],
                BaseStats: new(new Ir.CharacteristicOf(ThisCard, "Power"), new Ir.CharacteristicOf(ThisCard, "Toughness")),
                Keywords: [new("Haste")],
                Still: "Land")),
        new Ir.WasCast(ThisCard, You));
}
