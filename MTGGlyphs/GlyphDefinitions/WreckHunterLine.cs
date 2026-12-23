namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wreck Hunter, held whole with what it means.</summary>
/// <exampledoc>Wreck Hunter</exampledoc>
[WholeLine]
public class WreckHunterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, choose target player. you create a tapped powerstone token for each nonland card in that player's graveyard that was put there from the battlefield this turn. (it's an artifact with \"{t}: add {c}. this mana can't be spent to cast a nonartifact spell"];

    // One for each nonland card put there from the battlefield this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.CreateTokens(
            new Ir.TokenSpec(Tapped: true, Predefined: "Powerstone"),
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(CardType.Land)],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheBattlefield"]), "ThisTurn"))],
                        Zone: new("Graveyard", new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1")))))));
}
