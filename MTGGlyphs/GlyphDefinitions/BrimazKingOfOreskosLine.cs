namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Brimaz, King of Oreskos, held whole with what it means.</summary>
/// <exampledoc>Brimaz, King of Oreskos</exampledoc>
[WholeLine]
public class BrimazKingOfOreskosLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever brimaz blocks a creature, create a 1/1 white cat soldier creature token with vigilance that's blocking that creature"];

    // The cat enters blocking the creature Brimaz blocks.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.CombatEncounterEvent(
            ThisCard,
            "Blocks",
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1")),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Cat", "Soldier"],
                ["White"],
                1,
                1,
                Keywords: [new("Vigilance")],
                Blocking: new Ir.Reference("#1", "that creature")),
            1));
}
