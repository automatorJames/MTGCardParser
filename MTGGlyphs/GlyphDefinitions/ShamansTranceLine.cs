namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shaman's Trance, held whole with what it means.</summary>
/// <exampledoc>Shaman's Trance</exampledoc>
[WholeLine]
public class ShamansTranceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["other players can't play lands or cast spells from their graveyards this turn. you may play lands and cast spells from other players' graveyards this turn as though those cards were in your graveyard"];

    // Their graveyards closed to them and open to you this turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CantPlay(
                Player(Ir.PlayerKind.YourOpponents),
                "Play",
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], [CastFrom.Graveyards])),
                Duration: new Ir.ThisTurn()),
            new Ir.CantPlay(
                Player(Ir.PlayerKind.YourOpponents),
                "Cast",
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [CastFrom.Graveyards])),
                Duration: new Ir.ThisTurn()),
            new Ir.MayPlayFrom(
                You,
                [
                    new("Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land]))),
                    new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
                new("Graveyard", Player(Ir.PlayerKind.YourOpponents)),
                Duration: new Ir.ThisTurn(),
                Among: new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.YourOpponents)))))));
}
