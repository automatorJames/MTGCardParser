namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ria Ivor, Bane of Bladehold, held whole with what it means.</summary>
/// <exampledoc>Ria Ivor, Bane of Bladehold</exampledoc>
[WholeLine]
public class RiaIvorBaneOfBladeholdLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, the next time target creature would deal combat damage to one or more players this combat, prevent that damage. if damage is prevented this way, create that many 1/1 colorless phyrexian mite artifact creature tokens with toxic 1 and \"this token can't block"];

    // The shield ends with the combat, and its mites (that many, the damage prevented) are made as it prevents.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                new Ir.DealDamage(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                    [new(null, Player(Ir.PlayerKind.Players))],
                    Kind: "Combat")),
            Steps(
                new Ir.PreventDamage(new Ir.Special("ThatMuch")),
                new Ir.CreateTokens(
                    new Ir.TokenSpec(
                        ["Artifact", "Creature"],
                        ["Phyrexian", "Mite"],
                        ["Colorless"],
                        1,
                        1,
                        Abilities: [
                            new Ir.StaticAbility(
                                Steps(
                                    new Ir.Pump(null, Keywords: [new("Toxic", 1)]),
                                    new Ir.GrantAbility(null, new Ir.StaticAbility(new Ir.CombatRestriction(ThisCard, ["Block"])))))]),
                    new Ir.Special("ThatMany"))),
            new Ir.ThisTurn("Combat"),
            true));
}
