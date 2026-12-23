namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bronzehide Lion, held whole with what it means.</summary>
/// <exampledoc>Bronzehide Lion</exampledoc>
[WholeLine]
public class BronzehideLionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, return it to the battlefield. it's an aura enchantment with enchant creature you control and \"{g}{w}: enchanted creature gains indestructible until end of turn,\" and it loses all other abilities"];

    // Back as an aura granting indestructible for {g}{w}.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.Conditional(
            new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]))),
            Steps(
                new Ir.ChangeZone(ThisCard, new("Battlefield")),
                new Ir.Animate(ThisCard, Subtypes: ["Aura"], Types: ["Enchantment"]),
                new Ir.LoseAllAbilities(ThisCard),
                new Ir.GrantAbility(
                    ThisCard,
                    new Ir.ActivatedAbility(
                        [new Ir.PayMana(["{g}", "{w}"])],
                        new Ir.Pump(
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                            Keywords: [new("Indestructible")],
                            Duration: new Ir.UntilPhase(new("EndOfTurn"))))),
                new Ir.Attach(
                    ThisCard,
                    new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature], Controller: YouControl), 1, Other: true)))));
}
