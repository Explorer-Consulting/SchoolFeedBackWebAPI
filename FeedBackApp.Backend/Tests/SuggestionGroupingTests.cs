using Application.DTOs.Suggestions;
using Application.Services;
using Application.Services.Interfaces;
using FeedBackApp.Core.Email.Configuration;
using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;
using FeedBackApp.Core.Repositories;
using FluentAssertions;

namespace Tests;

[TestFixture]
public class SuggestionGroupingTests
{
    [TestCase("Matek", "matek")]
    [TestCase("  MATEK  ", "matek")]
    [TestCase("Matematika   tanár\t", "matematika tanár")]
    [TestCase("ÁRVÍZTŰRŐ Tükörfúrógép", "árvíztűrő tükörfúrógép")]
    [TestCase("a\u0301lta\u0301l", "áltál")]
    [TestCase("   ", "")]
    [TestCase(null, "")]
    public void Normalize_ProducesConsistentCaseInsensitiveKey(string? input, string expected)
    {
        DropDownAnswerHelper.Normalize(input).Should().Be(expected);
    }

    [Test]
    public void GroupSuggestions_GroupsByContentIgnoringCaseAndWhitespace()
    {
        var t1 = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
        var t2 = t1.AddMinutes(5);
        var t3 = t1.AddMinutes(10);

        var items = new[]
        {
            MakeSuggestion("ddsugg_q1_qA", "s1", "qA", null, "q1", "Budapest", t1),
            MakeSuggestion("ddsugg_q2_qA", "s1", "qA", null, "q2", "budapest", t2),
            MakeSuggestion("ddsugg_q3_qA", "s1", "qA", null, "q3", "Budapest", t3),
            MakeSuggestion("ddsugg_q4_qA", "s1", "qA", null, "q4", "  BUDAPEST  ", t3.AddMinutes(1)),
        };

        var groups = SuggestionService.GroupSuggestions(items);

        groups.Should().HaveCount(1);
        var g = groups[0];
        g.NormalizedKey.Should().Be("budapest");
        g.DisplayText.Should().Be("Budapest");
        g.Count.Should().Be(4);
        g.SuggestionIds.Should().Equal("ddsugg_q1_qA", "ddsugg_q2_qA", "ddsugg_q3_qA", "ddsugg_q4_qA");
        g.QuestionnaireIds.Should().Equal("q1", "q2", "q3", "q4");
        g.RawVariants.Should().Equal("Budapest", "budapest", "BUDAPEST");
        g.FirstCreatedAt.Should().Be(t1);
        g.LastCreatedAt.Should().Be(t3.AddMinutes(1));
    }

    [Test]
    public void GroupSuggestions_SeparatesByQuestionAndParentItemId()
    {
        var now = DateTimeOffset.UtcNow;
        var items = new[]
        {
            MakeSuggestion("id1", "s1", "qA", "p1", "qnr1", "Matek", now),
            MakeSuggestion("id2", "s1", "qA", "p2", "qnr2", "matek", now.AddMinutes(1)),
            MakeSuggestion("id3", "s1", "qB", "p1", "qnr3", "MATEK", now.AddMinutes(2)),
            MakeSuggestion("id4", "s1", "qA", null, "qnr4", "Matek", now.AddMinutes(3)),
            MakeSuggestion("id5", "s1", "qA", "", "qnr5", "matek", now.AddMinutes(4)),
        };

        var groups = SuggestionService.GroupSuggestions(items);

        groups.Should().HaveCount(4);
        groups.Single(g => g.QuestionId == "qA" && g.ParentItemId is null).Count.Should().Be(2);
        groups.Single(g => g.QuestionId == "qA" && g.ParentItemId == "p1").Count.Should().Be(1);
        groups.Single(g => g.QuestionId == "qA" && g.ParentItemId == "p2").Count.Should().Be(1);
        groups.Single(g => g.QuestionId == "qB" && g.ParentItemId == "p1").Count.Should().Be(1);
    }

    [Test]
    public void GroupSuggestions_HandlesLegacyEmptyNormalizedKey_AndMixedStatus()
    {
        var t1 = new DateTimeOffset(2026, 2, 1, 8, 0, 0, TimeSpan.Zero);
        var legacy = new DropDownSuggestion
        {
            Id = "id1",
            SurveyId = "s1",
            QuestionId = "q1",
            QuestionText = "Tantárgy",
            QuestionnaireId = "qnr1",
            RawText = "Fizika",
            NormalizedKey = string.Empty,
            Status = SuggestionStatus.Approved,
            CreatedAt = t1,
        };
        var pending = MakeSuggestion("id2", "s1", "q1", null, "qnr2", "fizika", t1.AddHours(1), SuggestionStatus.Pending);

        var groups = SuggestionService.GroupSuggestions([legacy, pending]);

        groups.Should().HaveCount(1);
        groups[0].NormalizedKey.Should().Be("fizika");
        groups[0].Count.Should().Be(2);
        groups[0].Status.Should().Be(SuggestionStatus.Pending);
    }

    [Test]
    public async Task SaveSuggestionsAsync_PopulatesNormalizedKey_AndNormalizesEmptyParentId()
    {
        var fakeRepo = new FakeSuggestionRepository();
        var service = new SuggestionService(fakeRepo, null!, new EmailConfiguration(), new FakeQueue());

        var questionnaire = new Questionnaire { Id = "qnr1", SurveyId = "survey1" };
        var templates = new List<QuestionTemplate>
        {
            new()
            {
                Id = "qParent",
                Question = "Megye",
                Category = "General",
                Type = QuestionType.DropDown,
                AllowOther = false,
                DropDownItems = [new DropDownItem { Id = "p1", Label = "Pest" }],
            },
            new()
            {
                Id = "qChild",
                Question = "Város",
                Category = "General",
                Type = QuestionType.FilteredDropDown,
                ParentQuestionId = "qParent",
                AllowOther = true,
                DropDownItems = [new DropDownItem { Id = "c1", Label = "Érd", ParentId = "p1" }],
            },
        };
        var answers = new List<QuestionAnswer>
        {
            new() { QuestionId = "qParent", Answer = "   " },
            new() { QuestionId = "qChild", Answer = "  Szeged   Új  " },
        };

        await service.SaveSuggestionsAsync(questionnaire, answers, templates);

        fakeRepo.LastUpserted.Should().HaveCount(1);
        var saved = fakeRepo.LastUpserted[0];
        saved.RawText.Should().Be("Szeged   Új");
        saved.NormalizedKey.Should().Be("szeged új");
        saved.ParentItemId.Should().BeNull();
    }

    [Test]
    public void GroupSuggestions_OrdersGroupsAndAliasesFromMostTypedToLeastTyped()
    {
        var t = new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);
        var items = new[]
        {
            // Group "kémia": count 1
            MakeSuggestion("id1", "s1", "q1", null, "qnr1", "Kémia", t),
            // Group "matek": count 4 -> aliases: "matek" (2), "Matek" (1), "MATEK" (1)
            MakeSuggestion("id2", "s1", "q1", null, "qnr2", "Matek", t.AddMinutes(1)),
            MakeSuggestion("id3", "s1", "q1", null, "qnr3", "matek", t.AddMinutes(2)),
            MakeSuggestion("id4", "s1", "q1", null, "qnr4", "MATEK", t.AddMinutes(3)),
            MakeSuggestion("id5", "s1", "q1", null, "qnr5", "matek", t.AddMinutes(4)),
            // Group "fizika": count 2
            MakeSuggestion("id6", "s1", "q1", null, "qnr6", "Fizika", t.AddMinutes(5)),
            MakeSuggestion("id7", "s1", "q1", null, "qnr7", "fizika", t.AddMinutes(6)),
        };

        var dtos = SuggestionService.GroupSuggestions(items)
            .Select(SuggestionGroupDTO.FromModel)
            .ToList();

        dtos.Select(d => (d.NormalizedKey, d.Count)).Should().Equal(
            ("matek", 4),
            ("fizika", 2),
            ("kémia", 1));

        dtos[0].DisplayText.Should().Be("matek");
        dtos[0].Aliases.Should().Equal("matek", "Matek", "MATEK");
        dtos[0].Status.Should().Be("Pending");
    }

    private static DropDownSuggestion MakeSuggestion(
        string id,
        string surveyId,
        string questionId,
        string? parentItemId,
        string questionnaireId,
        string rawText,
        DateTimeOffset createdAt,
        SuggestionStatus status = SuggestionStatus.Pending) =>
        new()
        {
            Id = id,
            SurveyId = surveyId,
            QuestionId = questionId,
            QuestionText = "Kérdés",
            ParentItemId = parentItemId,
            QuestionnaireId = questionnaireId,
            RawText = rawText,
            NormalizedKey = DropDownAnswerHelper.Normalize(rawText),
            Status = status,
            CreatedAt = createdAt,
        };

    private sealed class FakeSuggestionRepository : ISuggestionRepository
    {
        public List<DropDownSuggestion> LastUpserted { get; } = [];

        public Task<IReadOnlyList<DropDownSuggestion>> UpsertAsync(IEnumerable<DropDownSuggestion> suggestions)
        {
            LastUpserted.Clear();
            LastUpserted.AddRange(suggestions);
            return Task.FromResult<IReadOnlyList<DropDownSuggestion>>(LastUpserted.ToList());
        }

        public Task<IReadOnlyList<DropDownSuggestion>> GetBySurveyAsync(string surveyId, SuggestionStatus? status = null)
            => Task.FromResult<IReadOnlyList<DropDownSuggestion>>([]);

        public Task<IReadOnlyList<DropDownSuggestion>> GetPendingGroupAsync(
            string surveyId, string questionId, string? parentItemId, string normalizedKey)
            => Task.FromResult<IReadOnlyList<DropDownSuggestion>>([]);

        public Task<QuestionnaireTemplate?> GetTemplateAsync(string surveyId)
            => Task.FromResult<QuestionnaireTemplate?>(null);

        public Task AddDropDownItemAsync(string surveyId, string questionId, DropDownItem item)
            => Task.CompletedTask;

        public Task<int> RewriteQuestionnaireAnswersAsync(
            IEnumerable<string> questionnaireIds, string questionId, string newAnswer)
            => Task.FromResult(0);

        public Task UpdateStatusAsync(IEnumerable<string> suggestionIds, SuggestionStatus status)
            => Task.CompletedTask;

        public Task ReparentPendingChildrenAsync(
            string surveyId,
            IReadOnlyCollection<string> childQuestionIds,
            IReadOnlyList<DropDownSuggestion> parentSuggestions,
            string newParentItemId)
            => Task.CompletedTask;
    }

    private sealed class FakeQueue : ISuggestionNotificationQueue
    {
        public Task EnqueueAsync(SuggestionNotification notification) => Task.CompletedTask;
    }
}
