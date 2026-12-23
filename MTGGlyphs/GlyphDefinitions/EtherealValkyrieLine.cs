namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ethereal Valkyrie, held whole with what it means.</summary>
/// <exampledoc>Ethereal Valkyrie</exampledoc>
[WholeLine]
public class EtherealValkyrieLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature enters or attacks, draw a card, then exile a card from your hand face down. it becomes foretold. its foretell cost is its mana cost reduced by {2}. (on a later turn, you may cast it for its foretell cost, even if this creature has left the battlefield"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield", "Attacks"]),
        Steps(
            new Ir.Draw(You, 1),
            new Ir.Exile(
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Zone: new("Hand", You)), 1),
                Manner: "Foretold")));
}
