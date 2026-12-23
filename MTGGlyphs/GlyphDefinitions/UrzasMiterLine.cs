namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Urza's Miter, held whole with what it means.</summary>
/// <exampledoc>Urza's Miter</exampledoc>
[WholeLine]
public class UrzasMiterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an artifact you control is put into a graveyard from the battlefield, if it wasn't sacrificed, you may pay {3}. if you do, draw a card"];

    // Checks History.ObjectEvents.Sacrificed on the artifact put into a graveyard from the battlefield.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact], Controller: YouControl), Binding: "#1"),
            ["IsPutIntoAGraveyardFromTheBattlefield"]),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{3}"]), You), You),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.Draw(You, 1))),
        new Ir.Not(new Ir.Happened(new Ir.ObjectEvent(new Ir.Reference("#1", "it"), ["Sacrificed"]), "ThisTurn")));
}
