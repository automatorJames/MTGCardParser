namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aetherplasm, held whole with what it means.</summary>
/// <exampledoc>Aetherplasm</exampledoc>
[WholeLine]
public class AetherplasmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature blocks a creature, you may return this creature to its owner's hand. if you do, you may put a creature card from your hand onto the battlefield blocking that creature"];

    // Whenever this creature blocks a creature, you may return it to owner's hand; if you do, you may put a creature card from hand onto the battlefield blocking that creature.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.CombatEncounterEvent(ThisCard, "Blocks", new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]))),
        Steps(
            new Ir.Optional(new Ir.ChangeZone(ThisCard, new("Hand", Player(Ir.PlayerKind.OwnerOf))), You),
            new Ir.Conditional(
                new Ir.Did(null),
                new Ir.Optional(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Zone: new("Hand", You))),
                        new("Battlefield"),
                        States: ["Blocking"]),
                    You))));
}
