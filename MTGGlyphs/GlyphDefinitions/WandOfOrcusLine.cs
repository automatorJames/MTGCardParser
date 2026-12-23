namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wand of Orcus, held whole with what it means.</summary>
/// <exampledoc>Wand of Orcus</exampledoc>
[WholeLine]
public class WandOfOrcusLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever equipped creature attacks or blocks, it and zombies you control gain deathtouch until end of turn"];

    // The equipped creature and zombies you control gain deathtouch, as two grants.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
            ["AttacksOrBlocks"]),
        Steps(
            new Ir.Pump(
                new Ir.Reference("#1", "it", "creature"),
                Keywords: [new("Deathtouch")],
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Zombie], Controller: YouControl), Binding: "#2"),
                Keywords: [new("Deathtouch")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
