namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Celestial Toymaker, held whole with what it means.</summary>
/// <exampledoc>The Celestial Toymaker</exampledoc>
[WholeLine]
public class TheCelestialToymakerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " attacks, look at the top three cards of your library. exile any number of them in a face-down pile and the rest in a face-up pile. defending player chooses one of those piles. put that pile into your hand"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3,
                    Binding: "#1")),
            new Ir.SeparateIntoPiles(new Ir.Reference("#1", "them"), 2, true, You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.DefendingPlayer))]),
                    1),
                new("Hand", You)),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])))));
}
