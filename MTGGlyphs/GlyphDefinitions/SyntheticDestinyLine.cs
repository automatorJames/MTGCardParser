namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Synthetic Destiny, held whole with what it means.</summary>
/// <exampledoc>Synthetic Destiny</exampledoc>
[WholeLine]
public class SyntheticDestinyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile all creatures you control. at the beginning of the next end step, reveal cards from the top of your library until you reveal that many creature cards, put all creature cards revealed this way onto the battlefield, then shuffle the rest of the revealed cards into your library"];

    // As Mass Polymorph, at the next end step.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl), Binding: "#1")),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning")),
                Steps(
                    new Ir.RevealUntil(
                        You,
                        "Reveal",
                        new("Library", You),
                        new Ir.PlayerAction(
                            You,
                            "Reveal",
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature])),
                            Count: new Ir.CountOf(new Ir.Reference("#1", "those creatures")))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], [CardType.Creature, Ir.AffectedThisWay.RevealedThisWay])),
                        new("Battlefield")),
                    new Ir.ShuffleInto(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Library", You))))));
}
