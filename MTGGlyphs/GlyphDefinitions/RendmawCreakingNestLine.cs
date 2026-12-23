namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rendmaw, Creaking Nest, held whole with what it means.</summary>
/// <exampledoc>Rendmaw, Creaking Nest</exampledoc>
[WholeLine]
public class RendmawCreakingNestLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when rendmaw enters and whenever you play a card with two or more card types, each player creates a tapped 2/2 black bird creature token with flying. the tokens are goaded for the rest of the game. (they attack each combat if able and attack a player other than you if able"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent(
            [
                new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Spell],
                            With: [new Ir.CharacteristicBound(["CardTypes"], 2, Ir.Comparison.GreaterOrEqual)]))),
                new Ir.PlayerAction(
                    You,
                    "Played",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Land], With: [new Ir.CharacteristicBound(["CardTypes"], 2, Ir.Comparison.GreaterOrEqual)])))]),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(["Creature"], ["Bird"], ["Black"], 2, 2, Keywords: [new("Flying")], Tapped: true),
                1,
                Player: Player(Ir.PlayerKind.EachPlayer)),
            new Ir.KeywordAction(
                [new("Goad", Parameter: "RestOfGame")],
                Objects: new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])))));
}
