namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ainok Strike Leader, held whole with what it means.</summary>
/// <exampledoc>Ainok Strike Leader</exampledoc>
[Fallback]
public class AinokStrikeLeaderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack with this creature and/or your commander, for each opponent, create a 1/1 red goblin creature token that's tapped and attacking that player"];

    // Without a commander: when this creature attacks.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.ForEachOf(
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Goblin"], ["Red"], 1, 1, Tapped: true, Attacking: true), 1),
            new Ir.CountOf(
                new Ir.ObjectSelector(Ir.Quantifier.Each, new([Ir.ObjectKind.Player], [PlayerIdentity.Opponent]), Binding: "#2"))));
}
