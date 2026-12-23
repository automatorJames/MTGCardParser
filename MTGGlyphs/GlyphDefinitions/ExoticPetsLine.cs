namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Exotic Pets, held whole with what it means.</summary>
/// <exampledoc>Exotic Pets</exampledoc>
[WholeLine]
public class ExoticPetsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create two 1/1 blue fish creature tokens with \"this token can't be blocked.\" then for each kind of counter among creatures you control, put a counter of that kind on either of those tokens"];

    public override Joiner Joiner => Joiner.None;

    // Each kind among creatures you control once, on one of the two fish chosen (AddCounterOfEachKind.Among).
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Creature"],
                    ["Fish"],
                    ["Blue"],
                    1,
                    1,
                    Abilities: [
                        new Ir.SpellAbility(
                            new Ir.GrantAbility(null, new Ir.SpellAbility(new Ir.CombatRestriction(ThisCard, ["BeBlocked"]))))]),
                2),
            new Ir.AddCounterOfEachKind(
                new Ir.Reference(null, "those tokens"),
                Among: new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)))));
}
