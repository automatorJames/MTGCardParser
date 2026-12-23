namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ignite the Future, held whole with what it means.</summary>
/// <exampledoc>Ignite the Future</exampledoc>
[WholeLine]
public class IgniteTheFutureLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top three cards of your library. until the end of your next turn, you may play those cards. if this spell was cast from a graveyard, you may play cards this way without paying their mana costs"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3,
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.WasCast(ThisCard, null, new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.Reference("#1", "those cards"),
                        Free: true,
                        Duration: new Ir.UntilPhase(new("Turn", "End", You, true))),
                    You),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.Reference("#1", "those cards"),
                        Duration: new Ir.UntilPhase(new("Turn", "End", You, true))),
                    You))));
}
