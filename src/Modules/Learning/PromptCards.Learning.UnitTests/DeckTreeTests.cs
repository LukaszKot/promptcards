using PromptCards.Learning.Domain.Aggregates;
using PromptCards.Learning.Domain.ValueObjects;
using PromptCards.SharedKernel.Users;

namespace PromptCards.Learning.UnitTests;

public class DeckTreeTests
{
    private static readonly UserId User = new(Guid.NewGuid());
    private static readonly Preset DefaultPreset = Preset.CreateDefault(User);
    private static readonly PresetId OtherPreset = PresetId.New();
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    private readonly Deck _a = Create("A");
    private readonly Deck _b;
    private readonly Deck _c;
    private readonly Deck _z = Create("z");
    private readonly DeckTree _tree;

    public DeckTreeTests()
    {
        _b = Create("B", _a);
        _c = Create("C", _b);
        _tree = new DeckTree([_z, _c, _b, _a]);
    }

    [Fact]
    public void Decks_are_listed_parent_first_and_siblings_by_name()
    {
        var b2 = Create("a2", _a);

        Assert.Equal([_a, b2, _b, _c, _z], new DeckTree([_z, _c, b2, _b, _a]).InOrder());
    }

    [Fact]
    public void A_subtree_holds_the_deck_and_everything_below_it()
    {
        Assert.Equal([_a, _b, _c], _tree.GetSubtree(_a));
        Assert.Equal([_z], _tree.GetSubtree(_z));
    }

    [Fact]
    public void A_deck_is_found_by_its_full_path_in_any_case()
    {
        Assert.Equal(_c, _tree.Find(Path("a::b::c")));
        Assert.Null(_tree.Find(Path("B")));
        Assert.Null(_tree.Find(Path("A::B::C::D")));
    }

    [Fact]
    public void A_cycle_in_the_stored_decks_does_not_loop_forever()
    {
        var (x, y) = (Create("X"), Create("Y"));
        x.Update(x.TakeSnapshot() with { ParentId = y.Id }, Now);
        y.Update(y.TakeSnapshot() with { ParentId = x.Id }, Now);

        Assert.Equal([x, y], new DeckTree([x, y]).GetSubtree(x));
    }

    [Fact]
    public void A_very_deep_tree_is_supported()
    {
        var path = DeckPath.Create(string.Join("::", Enumerable.Repeat("x", 20_000))).Value;

        var created = new DeckTree([]).Create(User, path, null, null, DefaultPreset, Now).Value;

        Assert.Equal(20_000, new DeckTree(created).GetSubtree(created[0]).Count);
    }

    [Fact]
    public void A_path_reuses_the_decks_that_exist_and_creates_the_rest()
    {
        var created = _tree.Create(User, Path("a::B::New::Last"), OtherPreset, "Text", DefaultPreset, Now).Value;

        Assert.Equal(["New", "Last"], created.Select(deck => deck.Name.Value));
        Assert.Equal([_b.Id, created[0].Id], created.Select(deck => deck.ParentId));
        Assert.Equal([DefaultPreset.Id, OtherPreset], created.Select(deck => deck.PresetId));
        Assert.Equal([null, "Text"], created.Select(deck => deck.Description));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("a::b")]
    public void A_path_that_already_exists_is_refused(string path) =>
        Assert.Equal(Deck.NameTakenError, _tree.Create(User, Path(path), null, null, DefaultPreset, Now).Error);

    [Fact]
    public void The_same_name_is_allowed_under_another_parent() =>
        Assert.True(_tree.Create(User, Path("z::B"), null, null, DefaultPreset, Now).IsSuccess);

    [Fact]
    public void A_deck_can_move_to_another_parent_and_to_the_top()
    {
        Assert.True(_tree.Update(_b, _b.TakeSnapshot() with { ParentId = _z.Id }, Now).IsSuccess);
        Assert.Equal(_z.Id, _b.ParentId);
        Assert.True(_tree.Update(_c, _c.TakeSnapshot() with { ParentId = null }, Now).IsSuccess);
        Assert.Null(_c.ParentId);
    }

    [Fact]
    public void A_deck_cannot_move_into_itself_or_its_subdecks()
    {
        Assert.Equal(Deck.CycleError, _tree.Update(_a, _a.TakeSnapshot() with { ParentId = _a.Id }, Now).Error);
        Assert.Equal(Deck.CycleError, _tree.Update(_a, _a.TakeSnapshot() with { ParentId = _c.Id }, Now).Error);
        Assert.Null(_a.ParentId);
    }

    [Fact]
    public void A_deck_cannot_move_to_an_unknown_parent() =>
        Assert.Equal(Deck.UnknownError, _tree.Update(_a, _a.TakeSnapshot() with { ParentId = DeckId.New() }, Now).Error);

    [Fact]
    public void A_deck_cannot_take_the_name_of_a_sibling()
    {
        Assert.Equal(Deck.NameTakenError, _tree.Update(_a, _a.TakeSnapshot() with { Name = Name("Z") }, Now).Error);
        Assert.Equal(Deck.NameTakenError, _tree.Update(_z, _z.TakeSnapshot() with { ParentId = _a.Id, Name = Name("b") }, Now).Error);
    }

    [Fact]
    public void The_case_of_a_name_can_be_changed()
    {
        Assert.True(_tree.Update(_a, _a.TakeSnapshot() with { Name = Name("a") }, Now).IsSuccess);
        Assert.Equal("a", _a.Name.Value);
    }

    [Fact]
    public void The_default_deck_and_the_decks_above_it_cannot_be_deleted()
    {
        var standard = Deck.CreateDefault(User, DefaultPreset, Now);
        standard.Update(standard.TakeSnapshot() with { ParentId = _b.Id }, Now);
        var tree = new DeckTree([_a, _b, _c, _z, standard]);

        Assert.All([standard, _b, _a], deck => Assert.Equal(Deck.DefaultError, tree.GetDeletable(deck).Error));
        Assert.Equal([_c], tree.GetDeletable(_c).Value);
    }

    private static DeckName Name(string name) => DeckName.Create(name).Value;

    private static DeckPath Path(string path) => DeckPath.Create(path).Value;

    private static Deck Create(string name, Deck? parent = null) =>
        Deck.Create(User, parent?.Id, Name(name), DefaultPreset.Id, null, Now);
}
