namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Skophos Maze-Warden, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Skophos Maze-Warden</exampledoc>
[Fallback]
public class SkophosMazeWardenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another creature becomes the target of an ability of a land you control named labyrinth of skophos, you may have this creature fight that creature"];

    // May fight a creature your Labyrinth of Skophos targets.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Other: true, Binding: "#1"),
            ["BecomesTarget"],
            By: "Ability",
            Other: new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Land], Controller: YouControl, With: [new Ir.Named("Labyrinth of Skophos")]))),
        new Ir.Optional(new Ir.Fight(ThisCard, new Ir.Reference("#1", "that creature")), You));
}
