namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rise from the Wreck, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rise from the Wreck</exampledoc>
/// <examplecapture>return up to one target creature card, up to one target mount card, up to one target vehicle card, and up to one target creature card with no abilities from your graveyard to your hand</examplecapture>
[Fallback]
public class RiseFromTheWreckRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return up to one target creature card, up to one target mount card, up to one target vehicle card, and up to one target creature card with no abilities from your graveyard to your hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                        1,
                        true),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CreatureType.Mount], Zone: new("Graveyard", You)),
                        1,
                        true),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CreatureType.Vehicle], Zone: new("Graveyard", You)),
                        1,
                        true),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature, new("NoAbilities", false, "AbilityPresence")], Zone: new("Graveyard", You)),
                        1,
                        true)]),
            new("Hand", You)));
}
