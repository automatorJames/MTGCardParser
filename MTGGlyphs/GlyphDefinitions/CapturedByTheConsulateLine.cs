namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Captured by the Consulate, held whole with what it means.</summary>
/// <exampledoc>Captured by the Consulate</exampledoc>
[WholeLine]
public class CapturedByTheConsulateLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent casts a spell, if it has a single target, change the target to enchanted creature if able"];

    // A spell with a single target (one instance of the word target, chosen): its target changed to the enchanted creature where that is legal for it, else left (115.7a).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyOpponent),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], With: [new Ir.Targeting(null, "OnlyASingle")]))),
        new Ir.ChangeTargets(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])),
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]))));
}
