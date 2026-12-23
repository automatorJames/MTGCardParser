namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Photon, Mighty Marvel, held whole with what it means.</summary>
/// <exampledoc>Photon, Mighty Marvel</exampledoc>
[WholeLine]
public class PhotonMightyMarvelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever photon deals combat damage to a player, add that much mana of any one color. until end of turn, you don't lose this mana as steps and phases end"];

    // Whenever {this} deals combat damage to a player, add x mana of any one color, where x is that damage. until end of turn, you don't lose this mana as steps and phases end.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.LetVariable(
                new Ir.AddMana([new Ir.ManaChoice(new Ir.Variable("X"), "AnyOneColor")]),
                "X",
                new Ir.Special("ThatMuch")),
            new Ir.ManaDoesntEmpty(new Ir.UntilPhase(new("EndOfTurn")))));
}
