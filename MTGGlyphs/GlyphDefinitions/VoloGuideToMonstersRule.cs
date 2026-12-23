namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Volo, Guide to Monsters, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Volo, Guide to Monsters</exampledoc>
[Fallback]
public class VoloGuideToMonstersRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a creature spell that doesn't share a creature type with a creature you control or a creature card in your graveyard, copy that spell"];

    // Whenever you cast a creature spell not sharing a creature type with a creature you control or creature card in your graveyard, copy that spell.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [CardType.Creature],
                    With: [
                        new Ir.SharesCharacteristic(
                            "CreatureType",
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                            true),
                        new Ir.SharesCharacteristic(
                            "CreatureType",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You))),
                            true)]))),
        new Ir.CopySpell(new Ir.Reference(null, "that spell")));
}
