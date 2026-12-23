namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ink-Treader Nephilim, held whole with what it means.</summary>
/// <exampledoc>Ink-Treader Nephilim</exampledoc>
[WholeLine]
public class InkTreaderNephilimLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player casts an instant or sorcery spell, if that spell targets only this creature, copy the spell for each other creature that spell could target. each copy targets a different one of those creatures"];

    // A copy for each other target the spell could have, each aimed at a different one (Game.CopyForEachTarget).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyPlayer),
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]), new Ir.Targeting(ThisCard, "Only")]))),
        new Ir.CopySpell(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])),
            ForEachTarget: new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]))));
}
