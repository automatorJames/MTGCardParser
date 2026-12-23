namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Balefang the Unslayable, held whole with what it means.</summary>
/// <exampledoc>Balefang the Unslayable</exampledoc>
[WholeLine]
public class BalefangTheUnslayableLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when balefang enters, target opponent creates a tapped baneslayer angel token. the token is goaded for the rest of the game. (it's a {3}{w}{w} 5/5 angel creature with flying, first strike, lifelink, and protection from demons and from dragons"];

    // The named Baneslayer Angel token as its reminder describes (its printed mana cost {3}{w}{w} isn't kept on the token), goaded for good.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Creature"],
                    ["Angel"],
                    ["White"],
                    5,
                    5,
                    "Baneslayer Angel",
                    [
                        new("Flying"),
                        new("FirstStrike"),
                        new("Lifelink"),
                        new("Protection", Parameter: "demons"),
                        new("Protection", Parameter: "dragons")],
                    Tapped: true,
                    ManaCost: "{3}{W}{W}"),
                1,
                Player: new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")),
            new Ir.KeywordAction(
                [new("Goad", Parameter: "RestOfGame")],
                Objects: new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])))));
}
