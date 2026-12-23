namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Psychic Paper, held whole with what it means.</summary>
/// <exampledoc>Psychic Paper</exampledoc>
[Fallback]
public class PsychicPaperRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature has ward {1}, it can't be blocked, and its name and creature type are the last chosen name and creature type"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                    Keywords: [new("Ward", Cost: new Ir.PayMana(["{1}"]))])),
            new Ir.StaticAbility(
                new Ir.CombatRestriction(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                    ["BeBlocked"])),
            new Ir.StaticAbility(
                new Ir.NameGiven(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])))),
            new Ir.StaticAbility(
                new Ir.BecomesAspect(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                    [TypeDesignation.ChosenType],
                    Verb: "Is"))]);
}
