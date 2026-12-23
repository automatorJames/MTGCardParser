namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Three Dog, Galaxy News DJ, held whole with what it means.</summary>
/// <exampledoc>Three Dog, Galaxy News DJ</exampledoc>
[WholeLine]
public class ThreeDogGalaxyNewsDjLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack, you may pay {2} and sacrifice an aura attached to three dog. when you sacrifice an aura this way, for each other attacking creature you control, create a token that's a copy of that aura attached to that creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "Attacks"),
        Steps(
            new Ir.Optional(
                Steps(
                    new Ir.PayCost(new Ir.PayMana(["{2}"])),
                    new Ir.Sacrifice(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([CreatureType.Aura], With: [new Ir.Related(Ir.Relation.AttachedTo, ThisCard)]),
                            1,
                            Binding: "#1"))),
                You),
            new Ir.WhenDone(
                You,
                new Ir.ForEachOf(
                    Steps(
                        new Ir.CreateTokens(new Ir.TokenCopy(new Ir.Reference("#1", "that aura")), 1),
                        new Ir.Attach(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])),
                            new Ir.Reference("#2", "that creature"))),
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Creature], [CombatState.Attacking], YouControl),
                            Other: true,
                            Binding: "#2"))))));
}
