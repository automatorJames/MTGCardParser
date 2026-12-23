namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Harold and Bob, First Numens, held whole with what it means.</summary>
/// <exampledoc>Harold and Bob, First Numens</exampledoc>
[WholeLine]
public class HaroldAndBobFirstNumensLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when harold and bob dies, if it was a creature, return it to the battlefield. it's an aura enchantment with enchant forest you control and \"enchanted forest has '{t}: add three mana of any one color. you get two rad counters.'\" harold and bob loses all other abilities"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.Conditional(
            new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Forest]))),
            Steps(
                new Ir.ChangeZone(ThisCard, new("Battlefield")),
                new Ir.Animate(ThisCard, Subtypes: ["Aura"], Types: ["Enchantment"]),
                new Ir.LoseAllAbilities(ThisCard),
                new Ir.GrantAbility(
                    ThisCard,
                    new Ir.StaticAbility(
                        new Ir.GrantAbility(
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([LandType.Forest], [AttachedBy.Enchanted])),
                            new Ir.ActivatedAbility(
                                [new Ir.TapSelf()],
                                Steps(
                                    new Ir.AddMana([new Ir.ManaChoice(3, "AnyOneColor")]),
                                    new Ir.PutCounters(You, new("rad", 2))))))),
                new Ir.Attach(
                    ThisCard,
                    new Ir.ObjectSelector(Ir.Quantifier.Count, new([LandType.Forest], Controller: YouControl), 1)))),
        new Ir.ObjectIs(ThisCard, [CardType.Creature], Tense: "Was"));
}
