namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mirror Shield, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mirror Shield</exampledoc>
[Fallback]
public class MirrorShieldRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature gets +0/+2 and has hexproof and \"whenever a creature with deathtouch blocks or becomes blocked by this creature, destroy that creature"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
                0,
                2,
                [new("Hexproof")]),
            new Ir.GrantAbility(
                new Ir.Reference("#1", "equipped creature"),
                new Ir.TriggeredAbility(
                    new Ir.CombatEncounterEvent(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Creature], With: [new Ir.HasKeywords(["Deathtouch"])]),
                            Binding: "#2"),
                        "BlocksOrBecomesBlockedBy",
                        ThisCard),
                    new Ir.Destroy(new Ir.Reference("#2", "that creature"))))));
}
