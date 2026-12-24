namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Irencrag, held whole with what it means.</summary>
/// <exampledoc>The Irencrag</exampledoc>
[WholeLine]
public class TheIrencragLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a legendary creature you control enters, you may have ", Nib.This, " become a legendary equipment artifact named everflame, heroes' legacy. if you do, it gains equip {3} and \"equipped creature gets +3/+3\" and loses all other abilities"];

    // Everflame: a legendary equip {3}, +3/+3 equipment once a legend enters.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [Supertype.Legendary], YouControl), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Optional(
            Steps(
                new Ir.BecomeCopy(ThisCard, ThisCard, "Becomes", Exceptions: [new Ir.KeepsName("Everflame, Heroes' Legacy")]),
                new Ir.BecomesAspect(ThisCard, [Supertype.Legendary], true, Verb: "Is"),
                new Ir.Animate(ThisCard, Subtypes: ["Equipment"], Types: ["Artifact"]),
                new Ir.LoseAllAbilities(ThisCard),
                new Ir.GrantAbility(
                    ThisCard,
                    new Ir.ActivatedAbility(
                        [new Ir.PayMana(["{3}"])],
                        new Ir.Attach(
                            ThisCard,
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl)))),
                    Limits: new([new("SorcerySpeed")])),
                new Ir.GrantAbility(
                    ThisCard,
                    new Ir.StaticAbility(
                        new Ir.Pump(
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                            3,
                            3)))),
            You));
}
