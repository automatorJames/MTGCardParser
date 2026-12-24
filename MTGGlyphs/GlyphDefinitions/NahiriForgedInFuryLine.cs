namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nahiri, Forged in Fury, held whole with what it means.</summary>
/// <exampledoc>Nahiri, Forged in Fury</exampledoc>
[WholeLine]
public class NahiriForgedInFuryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an equipped creature you control attacks, exile the top card of your library. you may play that card this turn. you may cast equipment spells this way without paying their mana costs"];

    // The Equipment's free cast beside the play for its cost.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [PermanentDesignation.Equipped], YouControl)),
            ["Attacks"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.Lasting(new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#1", "that card")), You), new Ir.ThisTurn()),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "that card"), [CreatureType.Equipment]),
                new Ir.Lasting(new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#1", "that card"), Free: true), You), new Ir.ThisTurn()))));
}
