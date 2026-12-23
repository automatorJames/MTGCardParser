namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cherished Hatchling, held whole with what it means.</summary>
/// <exampledoc>Cherished Hatchling</exampledoc>
[WholeLine]
public class CherishedHatchlingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, you may cast dinosaur spells this turn as though they had flash, and whenever you cast a dinosaur spell this turn, it gains \"when this creature enters, you may have it fight another target creature"];

    // Dinosaur spells with flash this turn, each gaining an enter-the-battlefield fight.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        Steps(
            new Ir.CastAsThoughFlash(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [CreatureType.Dinosaur])),
                new Ir.ThisTurn()),
            new Ir.Lasting(
                new Ir.Delayed(
                    new Ir.SpellCastEvent(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CreatureType.Dinosaur]))),
                    new Ir.GrantAbility(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.It])),
                        new Ir.TriggeredAbility(
                            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
                            new Ir.Optional(
                                new Ir.Fight(
                                    ThisCard,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Target,
                                        new([CardType.Creature]),
                                        Other: true,
                                        Binding: "#1")),
                                You)))),
                new Ir.ThisTurn())));
}
