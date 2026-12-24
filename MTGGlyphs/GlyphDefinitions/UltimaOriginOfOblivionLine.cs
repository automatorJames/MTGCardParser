namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ultima, Origin of Oblivion, held whole with what it means.</summary>
/// <exampledoc>Ultima, Origin of Oblivion</exampledoc>
[WholeLine]
public class UltimaOriginOfOblivionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ultima attacks, put a blight counter on target land. for as long as that land has a blight counter on it, it loses all land types and abilities and has \"{t}: add {c}"];

    // A blight counter makes the land tap only for {c}.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.PutCounters(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Land]), Binding: "#2"), new("blight", 1)),
            new Ir.Lasting(
                Steps(
                    new Ir.LoseAllAbilities(new Ir.Reference("#2", "that land")),
                    new Ir.BecomesAspect(new Ir.Reference("#2", "that land"), [new Ir.Term("AllLandTypes", "TypeDesignation")], Negated: true),
                    new Ir.GrantAbility(
                        new Ir.Reference("#2", "that land"),
                        new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaAmount(["{c}"])])))),
                new Ir.While(new Ir.HasCountersCondition(new Ir.Reference("#2", "that land"), new("blight", 1), Tense: "Has")))));
}
