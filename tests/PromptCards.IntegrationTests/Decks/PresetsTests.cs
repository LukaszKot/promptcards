using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using PromptCards.IntegrationTests.Cards;

namespace PromptCards.IntegrationTests.Decks;

[Collection(ApiCollection.Name)]
public class PresetsTests(ApiFixture fixture)
{
    private const string DefaultOptions =
        """
        {
          "newPerDay": 20, "reviewsPerDay": 200, "newIgnoresReviewLimit": false,
          "learningSteps": "1m 10m", "relearningSteps": "10m",
          "desiredRetention": 0.9, "maximumInterval": 36500,
          "leechThreshold": 8, "leechAction": "tagAndSuspend",
          "buryNew": true, "buryReviews": true, "buryInterdayLearning": true,
          "newMix": "mixed", "interdayLearningMix": "mixed",
          "fsrsParameters": [0.212, 1.2931, 2.3065, 8.2956, 6.4133, 0.8334, 3.0194, 0.001, 1.8722, 0.1666,
                             0.796, 1.4835, 0.0614, 0.2629, 1.6483, 0.6014, 1.8729, 0.5425, 0.0912, 0.0658, 0.1542]
        }
        """;

    [Fact]
    public async Task The_default_preset_comes_first_with_the_default_options()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        await api.PostPresetAsync(new { name = "A comes before Default" });

        var first = (await api.GetPresetsAsync())[0];

        Assert.True(first.IsDefault);
        AssertOptions(DefaultOptions, first);
    }

    [Fact]
    public async Task A_new_preset_gets_the_default_options_except_those_sent()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var plain = await api.CreatePresetAsync();
        var custom = await api.CreatePresetAsync(new { newPerDay = 5, learningSteps = "30s 1d", relearningSteps = "" });

        AssertOptions(DefaultOptions, await api.GetPresetAsync(plain));
        AssertOptions(Changed(("newPerDay", 5), ("learningSteps", "30s 1d"), ("relearningSteps", "")), await api.GetPresetAsync(custom));
    }

    [Fact]
    public async Task An_update_changes_only_what_is_sent()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var id = await api.CreatePresetAsync(new { newPerDay = 5 });
        var before = await api.GetPresetAsync(id);

        await DecksApi.AssertNoContentAsync(api.PatchPresetAsync(id, new { options = new { desiredRetention = 0.8, leechAction = "tagOnly", newMix = "after" } }));
        var changed = await api.GetPresetAsync(id);
        await DecksApi.AssertNoContentAsync(api.PatchPresetAsync(id, new { name = "Renamed" }));
        var renamed = await api.GetPresetAsync(id);

        Assert.Equal(before.Name, changed.Name);
        AssertOptions(Changed(("newPerDay", 5), ("desiredRetention", 0.8), ("leechAction", "tagOnly"), ("newMix", "after")), changed);
        Assert.Equal("Renamed", renamed.Name);
        AssertOptions(changed.Options.GetRawText(), renamed);
    }

    [Theory]
    [InlineData("""{"desiredRetention":0.69}""", "preset.desired-retention-out-of-range")]
    [InlineData("""{"desiredRetention":0.98}""", "preset.desired-retention-out-of-range")]
    [InlineData("""{"learningSteps":""}""", "preset.no-learning-steps")]
    [InlineData("""{"learningSteps":"10"}""", "preset.invalid-steps")]
    [InlineData("""{"relearningSteps":"36501d"}""", "preset.step-too-long")]
    [InlineData("""{"newPerDay":-1}""", "preset.negative-daily-limit")]
    [InlineData("""{"maximumInterval":0}""", "preset.maximum-interval-out-of-range")]
    [InlineData("""{"leechAction":"delete"}""", "preset.unknown-leech-action")]
    [InlineData("""{"newMix":"0"}""", "preset.unknown-mix")]
    [InlineData("""{"fsrsParameters":[1,2]}""", "preset.invalid-fsrs-parameters")]
    public async Task Invalid_options_are_refused(string options, string code)
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var id = await api.CreatePresetAsync();
        var sent = JsonNode.Parse(options);

        await api.Cards.AssertRefusedAsync(await api.PostPresetAsync(new { name = "P", options = sent }), HttpStatusCode.BadRequest, code);
        await api.Cards.AssertRefusedAsync(await api.PatchPresetAsync(id, new { options = sent }), HttpStatusCode.BadRequest, code);
        AssertOptions(DefaultOptions, await api.GetPresetAsync(id));
    }

    [Fact]
    public async Task A_preset_needs_a_name()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);

        await api.Cards.AssertRefusedAsync(await api.PostPresetAsync(new { name = " " }), HttpStatusCode.BadRequest, "preset.empty-name");
    }

    [Fact]
    public async Task The_default_preset_can_be_changed_but_not_deleted()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Mary);
        var id = (await api.GetPresetsAsync()).Single(preset => preset.IsDefault).Id;

        await DecksApi.AssertNoContentAsync(api.PatchPresetAsync(id, new { name = "Mine", options = new { buryNew = false } }));
        await api.Cards.AssertRefusedAsync(await api.DeletePresetAsync(id), HttpStatusCode.BadRequest, "preset.default");

        var preset = await api.GetPresetAsync(id);
        Assert.Equal(("Mine", true), (preset.Name, preset.IsDefault));
        AssertOptions(Changed(("buryNew", false)), preset);
        await DecksApi.AssertNoContentAsync(api.PatchPresetAsync(id, new { name = "Default", options = new { buryNew = true } }));
    }

    [Fact]
    public async Task Another_user_s_preset_is_not_found()
    {
        using var annie = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        using var mary = await DecksApi.ForAsync(fixture, ApiFixture.Mary);
        var id = await mary.CreatePresetAsync();

        Assert.DoesNotContain(await annie.GetPresetsAsync(), preset => preset.Id == id);
        await annie.Cards.AssertRefusedAsync(await annie.PatchPresetAsync(id, new { name = "X" }), HttpStatusCode.NotFound, "preset.not-found");
        await annie.Cards.AssertRefusedAsync(await annie.DeletePresetAsync(id), HttpStatusCode.NotFound, "preset.not-found");
    }

    [Fact]
    public async Task Changing_a_preset_leaves_schedules_alone()
    {
        using var api = await DecksApi.ForAsync(fixture, ApiFixture.Annie);
        var card = await api.Cards.CreateOneAsync("basicReverse", new { front = CardsApi.Unique("Q"), back = "A" });
        await api.Cards.MarkReviewedAsync(card.CardId);
        var before = await api.Cards.GetAsync(card.CardId);
        var presetId = (await api.GetPresetsAsync())[0].Id;

        await DecksApi.AssertNoContentAsync(api.PatchPresetAsync(presetId, new { options = new { desiredRetention = 0.8, maximumInterval = 5 } }));

        Assert.Equal(before.Prompts, (await api.Cards.GetAsync(card.CardId)).Prompts);
        await DecksApi.AssertNoContentAsync(api.PatchPresetAsync(presetId, new { options = new { desiredRetention = 0.9, maximumInterval = 36500 } }));
    }

    private static string Changed(params (string Name, JsonNode Value)[] changes)
    {
        var options = JsonNode.Parse(DefaultOptions)!.AsObject();
        changes.ToList().ForEach(change => options[change.Name] = change.Value);

        return options.ToJsonString();
    }

    private static void AssertOptions(string expected, PresetRow actual) =>
        Assert.True(
            JsonElement.DeepEquals(JsonDocument.Parse(expected).RootElement, actual.Options),
            $"Expected {expected}, got {actual.Options}");
}
