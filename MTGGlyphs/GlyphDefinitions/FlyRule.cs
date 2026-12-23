namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fly, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Fly</exampledoc>
[Fallback]
public class FlyRule : Glyph, ICardSpecific
{
    public override Joiner Joiner => Joiner.None;
    public override Nib[] Nibs => ["enchanted creature has ", Nib.This, "ing and \"whenever this creature deals combat damage to a player, venture into the dungeon"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                Keywords: [new("Flying")]),
            new Ir.GrantAbility(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                new Ir.TriggeredAbility(
                    new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
                    new Ir.KeywordAction([new("Venture")])))));
}
