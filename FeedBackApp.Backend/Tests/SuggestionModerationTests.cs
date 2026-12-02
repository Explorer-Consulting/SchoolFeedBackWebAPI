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
public class SuggestionModerationTests
{
    private const string SurveyId = "8f4e0f1d-f0b3-4b33-aa2a-17bf8104dbd2";

    [Test]
    public async Task Approve_AddsAutoIdDropDownItem_RewritesAnswers_AndMarksApproved()
    {
        var repo = CreateSeededRepo();
        var service = CreateService(repo);

        var result = await service.ApproveSuggestionGroupAsync(SurveyId, new ApproveSuggestionRequestDTO
        {
            QuestionId = "qCity",
            ParentItemId = "p1",
            NormalizedKey = "szeged",
        });

        result.Success.Should().BeTrue();
        result.Status.Should().Be("Approved");
        result.ItemId.Should().StartWith("dd_").And.HaveLength(11);
        result.ItemLabel.Should().Be("Szeged"); // most frequent alias
        result.UpdatedSuggestions.Should().Be(2);
        result.UpdatedQuestionnaires.Should().Be(2);

        var cityQuestion = repo.Template.QuestionTemplates.Single(q => q.Id == "qCity");
        cityQuestion.DropDownItems.Should().ContainSingle(i =>
            i.Id == result.ItemId && i.Label == "Szeged" && i.ParentId == "p1");

        repo.Questionnaires["qnr1"].QuestionnaireResults.Single(a => a.QuestionId == "qCity").Answer
            .Should().Be(result.ItemId);
        repo.Questionnaires["qnr2"].QuestionnaireResults.Single(a => a.QuestionId == "qCity").Answer
            .Should().Be(result.ItemId);

        repo.Suggestions.Where(s => s.QuestionId == "qCity").Should().OnlyContain(s => s.Status == SuggestionStatus.Approved);
    }

    [Test]
    public async Task ApproveParent_ReparentsPendingChild_ThenChildCanBeApproved()
    {
        const string countyAnswer = "Somogy";
        const string cityAnswer = "Kaposvár";

        var repo = CreateSeededRepo();
        var service = CreateService(repo);

        repo.Questionnaires["qnr3"] = new Questionnaire
        {
            Id = "qnr3",
            SurveyId = SurveyId,
            QuestionnaireResults =
            [
                new QuestionAnswer { QuestionId = "qCounty", Answer = countyAnswer },
                new QuestionAnswer { QuestionId = "qCity", Answer = cityAnswer },
            ],
        };

        repo.Suggestions.AddRange(
        [
            new DropDownSuggestion
            {
                Id = "ddsugg_qnr3_qCounty",
                SurveyId = SurveyId,
                QuestionId = "qCounty",
                QuestionnaireId = "qnr3",
                RawText = countyAnswer,
                NormalizedKey = DropDownAnswerHelper.Normalize(countyAnswer),
            },
            new DropDownSuggestion
            {
                Id = "ddsugg_qnr3_qCity",
                SurveyId = SurveyId,
                QuestionId = "qCity",
                ParentItemId = countyAnswer,
                QuestionnaireId = "qnr3",
                RawText = cityAnswer,
                NormalizedKey = DropDownAnswerHelper.Normalize(cityAnswer),
            },
        ]);

        var parentResult = await service.ApproveSuggestionGroupAsync(
            SurveyId,
            new ApproveSuggestionRequestDTO
            {
                QuestionId = "qCounty",
                NormalizedKey = DropDownAnswerHelper.Normalize(countyAnswer),
                Label = "Somogy vármegye",
            });

        parentResult.Success.Should().BeTrue();
        parentResult.ItemId.Should().NotBeNullOrWhiteSpace();

        var child = repo.Suggestions.Single(s => s.Id == "ddsugg_qnr3_qCity");
        child.ParentItemId.Should().Be(parentResult.ItemId);
        child.Status.Should().Be(SuggestionStatus.Pending);

        var childResult = await service.ApproveSuggestionGroupAsync(
            SurveyId,
            new ApproveSuggestionRequestDTO
            {
                QuestionId = "qCity",
                ParentItemId = child.ParentItemId,
                NormalizedKey = DropDownAnswerHelper.Normalize(cityAnswer),
                Label = cityAnswer,
            });

        childResult.Success.Should().BeTrue();
        repo.Template.QuestionTemplates.Single(q => q.Id == "qCity")
            .DropDownItems.Should().ContainSingle(item =>
                item.Id == childResult.ItemId &&
                item.ParentId == parentResult.ItemId);
    }

    [Test]
    public async Task Approve_RespectsCustomItemIdAndLabel()
    {
        var repo = CreateSeededRepo();
        var service = CreateService(repo);

        var result = await service.ApproveSuggestionGroupAsync(SurveyId, new ApproveSuggestionRequestDTO
        {
            QuestionId = "qCity",
            ParentItemId = "p1",
            NormalizedKey = "szeged",
            ItemId = "szg",
            Label = "Szeged (Megyei jogú)",
        });

        result.Success.Should().BeTrue();
        result.ItemId.Should().Be("szg");
        result.ItemLabel.Should().Be("Szeged (Megyei jogú)");
        repo.Questionnaires["qnr1"].QuestionnaireResults.Single(a => a.QuestionId == "qCity").Answer
            .Should().Be("szg");
    }

    [Test]
    public async Task Approve_FilteredDropDownWithMissingParentItem_ReturnsBadRequest()
    {
        var repo = CreateSeededRepo();
        repo.Suggestions.Add(new DropDownSuggestion
        {
            Id = "ddsugg_qnr3_qCity",
            SurveyId = SurveyId,
            QuestionId = "qCity",
            QuestionText = "Város",
            ParentItemId = "missing_parent",
            QuestionnaireId = "qnr3",
            RawText = "Gyula",
            NormalizedKey = "gyula",
            Status = SuggestionStatus.Pending,
        });
        var service = CreateService(repo);

        var result = await service.ApproveSuggestionGroupAsync(SurveyId, new ApproveSuggestionRequestDTO
        {
            QuestionId = "qCity",
            ParentItemId = "missing_parent",
            NormalizedKey = "gyula",
        });

        result.Success.Should().BeFalse();
        result.ErrorKind.Should().Be(SuggestionModerationErrorKind.BadRequest);
    }

    [Test]
    public async Task Approve_DuplicateLabel_ReturnsBadRequest()
    {
        var repo = CreateSeededRepo();
        repo.Suggestions.Add(new DropDownSuggestion
        {
            Id = "ddsugg_qnr4_qCity",
            SurveyId = SurveyId,
            QuestionId = "qCity",
            QuestionText = "Város",
            ParentItemId = "p1",
            QuestionnaireId = "qnr4",
            RawText = "érd",
            NormalizedKey = "érd",
            Status = SuggestionStatus.Pending,
        });
        var service = CreateService(repo);

        var result = await service.ApproveSuggestionGroupAsync(SurveyId, new ApproveSuggestionRequestDTO
        {
            QuestionId = "qCity",
            ParentItemId = "p1",
            NormalizedKey = "érd",
        });

        result.Success.Should().BeFalse();
        result.ErrorKind.Should().Be(SuggestionModerationErrorKind.BadRequest);
    }

    [Test]
    public async Task Map_RewritesAnswersToTargetItem_AndMarksMapped()
    {
        var repo = CreateSeededRepo();
        var service = CreateService(repo);

        var result = await service.MapSuggestionGroupAsync(SurveyId, new MapSuggestionRequestDTO
        {
            QuestionId = "qCity",
            ParentItemId = "p1",
            NormalizedKey = "szeged",
            TargetItemId = "c1",
        });

        result.Success.Should().BeTrue();
        result.Status.Should().Be("Mapped");
        result.ItemId.Should().Be("c1");
        result.ItemLabel.Should().Be("Érd");
        result.UpdatedSuggestions.Should().Be(2);
        result.UpdatedQuestionnaires.Should().Be(2);

        repo.Questionnaires["qnr1"].QuestionnaireResults.Single(a => a.QuestionId == "qCity").Answer.Should().Be("c1");
        repo.Questionnaires["qnr2"].QuestionnaireResults.Single(a => a.QuestionId == "qCity").Answer.Should().Be("c1");
        repo.Suggestions.Where(s => s.QuestionId == "qCity").Should().OnlyContain(s => s.Status == SuggestionStatus.Mapped);
        repo.Template.QuestionTemplates.Single(q => q.Id == "qCity").DropDownItems.Should().HaveCount(1);
    }

    [Test]
    public async Task Map_UnknownTargetItem_ReturnsBadRequest()
    {
        var repo = CreateSeededRepo();
        var service = CreateService(repo);

        var result = await service.MapSuggestionGroupAsync(SurveyId, new MapSuggestionRequestDTO
        {
            QuestionId = "qCity",
            ParentItemId = "p1",
            NormalizedKey = "szeged",
            TargetItemId = "does_not_exist",
        });

        result.Success.Should().BeFalse();
        result.ErrorKind.Should().Be(SuggestionModerationErrorKind.BadRequest);
    }

    [Test]
    public async Task Reject_MarksRejected_AndLeavesAnswersUntouchedForUnknownCount()
    {
        var repo = CreateSeededRepo();
        var service = CreateService(repo);

        var result = await service.RejectSuggestionGroupAsync(SurveyId, new RejectSuggestionRequestDTO
        {
            QuestionId = "qCity",
            ParentItemId = "p1",
            NormalizedKey = "szeged",
        });

        result.Success.Should().BeTrue();
        result.Status.Should().Be("Rejected");
        result.UpdatedSuggestions.Should().Be(2);
        result.UpdatedQuestionnaires.Should().Be(0);

        repo.Questionnaires["qnr1"].QuestionnaireResults.Single(a => a.QuestionId == "qCity").Answer.Should().Be("Szeged");
        repo.Questionnaires["qnr2"].QuestionnaireResults.Single(a => a.QuestionId == "qCity").Answer.Should().Be("szeged");
        repo.Suggestions.Where(s => s.QuestionId == "qCity").Should().OnlyContain(s => s.Status == SuggestionStatus.Rejected);
        repo.Template.QuestionTemplates.Single(q => q.Id == "qCity").DropDownItems.Should().HaveCount(1);
    }

    [Test]
    public async Task Reject_WhenNoPendingGroupFound_ReturnsNotFound()
    {
        var repo = CreateSeededRepo();
        var service = CreateService(repo);

        var result = await service.RejectSuggestionGroupAsync(SurveyId, new RejectSuggestionRequestDTO
        {
            QuestionId = "qCity",
            ParentItemId = "p1",
            NormalizedKey = "nonexistent",
        });

        result.Success.Should().BeFalse();
        result.ErrorKind.Should().Be(SuggestionModerationErrorKind.NotFound);
    }

    private static SuggestionService CreateService(InMemorySuggestionRepository repo) =>
        new(repo, null!, new EmailConfiguration(), new NoOpQueue());

    private static InMemorySuggestionRepository CreateSeededRepo()
    {
        var t = new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero);
        var template = new QuestionnaireTemplate
        {
            Id = $"questiontemplates_{SurveyId}",
            Title = "Test Survey",
            QuestionTemplates =
            [
                new QuestionTemplate
                {
                    Id = "qCounty",
                    Question = "Megye",
                    Category = "General",
                    Type = QuestionType.DropDown,
                    DropDownItems = [new DropDownItem { Id = "p1", Label = "Pest" }],
                },
                new QuestionTemplate
                {
                    Id = "qCity",
                    Question = "Város",
                    Category = "General",
                    Type = QuestionType.FilteredDropDown,
                    ParentQuestionId = "qCounty",
                    AllowOther = true,
                    DropDownItems = [new DropDownItem { Id = "c1", Label = "Érd", ParentId = "p1" }],
                },
            ],
        };

        var repo = new InMemorySuggestionRepository(template);
        repo.Questionnaires["qnr1"] = new Questionnaire
        {
            Id = "qnr1",
            SurveyId = SurveyId,
            QuestionnaireResults = [new QuestionAnswer { QuestionId = "qCity", Answer = "Szeged" }],
        };
        repo.Questionnaires["qnr2"] = new Questionnaire
        {
            Id = "qnr2",
            SurveyId = SurveyId,
            QuestionnaireResults = [new QuestionAnswer { QuestionId = "qCity", Answer = "szeged" }],
        };
        repo.Suggestions.AddRange(
        [
            new DropDownSuggestion
            {
                Id = "ddsugg_qnr1_qCity",
                SurveyId = SurveyId,
                QuestionId = "qCity",
                QuestionText = "Város",
                ParentItemId = "p1",
                QuestionnaireId = "qnr1",
                RawText = "Szeged",
                NormalizedKey = "szeged",
                Status = SuggestionStatus.Pending,
                CreatedAt = t,
            },
            new DropDownSuggestion
            {
                Id = "ddsugg_qnr2_qCity",
                SurveyId = SurveyId,
                QuestionId = "qCity",
                QuestionText = "Város",
                ParentItemId = "p1",
                QuestionnaireId = "qnr2",
                RawText = "szeged",
                NormalizedKey = "szeged",
                Status = SuggestionStatus.Pending,
                CreatedAt = t.AddMinutes(1),
            },
        ]);

        return repo;
    }

    private sealed class InMemorySuggestionRepository(QuestionnaireTemplate template) : ISuggestionRepository
    {
        public QuestionnaireTemplate Template { get; } = template;
        public List<DropDownSuggestion> Suggestions { get; } = [];
        public Dictionary<string, Questionnaire> Questionnaires { get; } = [];

        public Task<IReadOnlyList<DropDownSuggestion>> UpsertAsync(IEnumerable<DropDownSuggestion> suggestions)
            => Task.FromResult<IReadOnlyList<DropDownSuggestion>>(suggestions.ToList());

        public Task<IReadOnlyList<DropDownSuggestion>> GetBySurveyAsync(string surveyId, SuggestionStatus? status = null)
            => Task.FromResult<IReadOnlyList<DropDownSuggestion>>(
                Suggestions.Where(s => s.SurveyId == surveyId && (!status.HasValue || s.Status == status.Value)).ToList());

        public Task<IReadOnlyList<DropDownSuggestion>> GetPendingGroupAsync(
            string surveyId, string questionId, string? parentItemId, string normalizedKey)
        {
            var targetParent = string.IsNullOrWhiteSpace(parentItemId) ? null : parentItemId;
            var targetKey = DropDownAnswerHelper.Normalize(normalizedKey);
            var matches = Suggestions
                .Where(s => s.SurveyId == surveyId
                         && s.QuestionId == questionId
                         && s.Status == SuggestionStatus.Pending
                         && string.Equals(string.IsNullOrWhiteSpace(s.ParentItemId) ? null : s.ParentItemId, targetParent, StringComparison.Ordinal)
                         && string.Equals(string.IsNullOrEmpty(s.NormalizedKey) ? DropDownAnswerHelper.Normalize(s.RawText) : s.NormalizedKey, targetKey, StringComparison.Ordinal))
                .ToList();
            return Task.FromResult<IReadOnlyList<DropDownSuggestion>>(matches);
        }

        public Task<QuestionnaireTemplate?> GetTemplateAsync(string surveyId)
            => Task.FromResult<QuestionnaireTemplate?>(Template);

        public Task AddDropDownItemAsync(string surveyId, string questionId, DropDownItem item)
        {
            Template.QuestionTemplates.Single(q => q.Id == questionId).DropDownItems.Add(item);
            return Task.CompletedTask;
        }

        public Task<int> RewriteQuestionnaireAnswersAsync(
            IEnumerable<string> questionnaireIds, string questionId, string newAnswer)
        {
            var count = 0;
            foreach (var id in questionnaireIds.Distinct(StringComparer.Ordinal))
            {
                if (!Questionnaires.TryGetValue(id, out var q)) continue;
                var ans = q.QuestionnaireResults.FirstOrDefault(a => a.QuestionId == questionId);
                if (ans is not null && ans.Answer != newAnswer)
                {
                    ans.Answer = newAnswer;
                    count++;
                }
            }
            return Task.FromResult(count);
        }

        public Task UpdateStatusAsync(IEnumerable<string> suggestionIds, SuggestionStatus status)
        {
            var set = suggestionIds.ToHashSet(StringComparer.Ordinal);
            foreach (var s in Suggestions.Where(x => set.Contains(x.Id)))
                s.Status = status;
            return Task.CompletedTask;
        }

        public Task ReparentPendingChildrenAsync(
            string surveyId,
            IReadOnlyCollection<string> childQuestionIds,
            IReadOnlyList<DropDownSuggestion> parentSuggestions,
            string newParentItemId)
        {
            foreach (var parent in parentSuggestions)
            {
                foreach (var child in Suggestions.Where(s =>
                    s.SurveyId == surveyId &&
                    s.QuestionnaireId == parent.QuestionnaireId &&
                    childQuestionIds.Contains(s.QuestionId) &&
                    s.Status == SuggestionStatus.Pending &&
                    s.ParentItemId?.Trim() == parent.RawText))
                {
                    child.ParentItemId = newParentItemId;
                }
            }

            return Task.CompletedTask;
        }
    }

    private sealed class NoOpQueue : ISuggestionNotificationQueue
    {
        public Task EnqueueAsync(SuggestionNotification notification) => Task.CompletedTask;
    }
}
