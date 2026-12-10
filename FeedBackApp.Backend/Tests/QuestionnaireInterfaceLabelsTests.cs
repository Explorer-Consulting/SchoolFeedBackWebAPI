using System.Text.Json;
using Application.DTOs.Questionnaire;
using Application.DTOs.Survey;
using Application.Extensions.QuestionnaireExtensions;
using Application.Services;
using Application.Validation.CreateValidation;
using FeedBackApp.Backend.Infrastructure.Configuration;
using FeedBackApp.Core.Model;
using FeedBackApp.Core.Model.Enum;
using FeedBackApp.Core.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;

namespace Tests;

[TestFixture]
public class QuestionnaireInterfaceLabelsTests
{
    [Test]
    public void ToModel_TrimsWhitespace_PreservesMultiWordUnicodePhrases()
    {
        var dto = new QuestionnaireInterfaceLabelsDTO
        {
            SelectionHeading = "  Egyetemi visszajelzés – 2026  ",
            SubjectLabel = "  Study level  ",
            SubjectPlaceholder = "  Select your current study level  ",
            TeacherLabel = "  University  ",
            TeacherPlaceholder = "  Select a university from the list  ",
            SelectionHint = "  Select the study level and university to display the questionnaire.  ",
            SelectionWarning = "  Please select both study level and university.  "
        };

        var model = dto.ToModel();

        model.Should().NotBeNull();
        model!.SelectionHeading.Should().Be("Egyetemi visszajelzés – 2026");
        model.SubjectLabel.Should().Be("Study level");
        model.SubjectPlaceholder.Should().Be("Select your current study level");
        model.TeacherLabel.Should().Be("University");
        model.TeacherPlaceholder.Should().Be("Select a university from the list");
        model.SelectionHint.Should().Be("Select the study level and university to display the questionnaire.");
        model.SelectionWarning.Should().Be("Please select both study level and university.");
    }

    [Test]
    public void ToModel_PartialLabels_LeavesOmittedAndWhitespaceFieldsNull()
    {
        var dto = new QuestionnaireInterfaceLabelsDTO
        {
            SubjectLabel = "Study level",
            TeacherLabel = "University",
            SelectionHeading = "   ",
            SubjectPlaceholder = null
        };

        var model = dto.ToModel();

        model.Should().NotBeNull();
        model!.SubjectLabel.Should().Be("Study level");
        model.TeacherLabel.Should().Be("University");
        model.SelectionHeading.Should().BeNull();
        model.SubjectPlaceholder.Should().BeNull();
        model.TeacherPlaceholder.Should().BeNull();
        model.SelectionHint.Should().BeNull();
        model.SelectionWarning.Should().BeNull();
    }

    [Test]
    public void ToModel_AllWhitespaceOrNull_ReturnsNull()
    {
        QuestionnaireInterfaceLabelsDTO? nullDto = null;
        nullDto.ToModel().Should().BeNull();

        var blankDto = new QuestionnaireInterfaceLabelsDTO
        {
            SelectionHeading = "   ",
            SubjectLabel = "",
            TeacherLabel = "\t\n"
        };
        blankDto.ToModel().Should().BeNull();
    }

    [Test]
    public void ToDto_EmptyOrNullModel_ReturnsNull()
    {
        QuestionnaireInterfaceLabels? nullModel = null;
        nullModel.ToDto().Should().BeNull();

        var emptyModel = new QuestionnaireInterfaceLabels
        {
            SubjectLabel = "  "
        };
        emptyModel.ToDto().Should().BeNull();
    }

    [Test]
    public async Task Validator_AcceptsNullInterfaceLabels_ForBackwardCompatibility()
    {
        var validator = new CreateSurveyMetadataValidator();
        var dto = CreateValidSurveyDto(interfaceLabels: null);

        var result = await validator.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Test]
    public async Task Validator_AcceptsMultiWordPhrases_UpToMaxLength()
    {
        var validator = new CreateSurveyMetadataValidator();
        var exactMax = new string('a', QuestionnaireInterfaceLabels.MaxLabelLength);
        var dto = CreateValidSurveyDto(new QuestionnaireInterfaceLabelsDTO
        {
            SelectionHeading = $"  {exactMax}  ",
            SubjectLabel = "Study level",
            SubjectPlaceholder = "Select a study level",
            TeacherLabel = "University",
            TeacherPlaceholder = "Select a university",
            SelectionHint = "Select the study level and university to display the questionnaire.",
            SelectionWarning = "Please select the study level and university."
        });

        var result = await validator.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [TestCase("selectionHeading")]
    [TestCase("subjectLabel")]
    [TestCase("subjectPlaceholder")]
    [TestCase("teacherLabel")]
    [TestCase("teacherPlaceholder")]
    [TestCase("selectionHint")]
    [TestCase("selectionWarning")]
    public async Task Validator_RejectsAnyLabelExceedingMaxLength(string fieldName)
    {
        var validator = new CreateSurveyMetadataValidator();
        var tooLong = new string('x', QuestionnaireInterfaceLabels.MaxLabelLength + 1);
        var labels = new QuestionnaireInterfaceLabelsDTO();

        switch (fieldName)
        {
            case "selectionHeading": labels.SelectionHeading = tooLong; break;
            case "subjectLabel": labels.SubjectLabel = tooLong; break;
            case "subjectPlaceholder": labels.SubjectPlaceholder = tooLong; break;
            case "teacherLabel": labels.TeacherLabel = tooLong; break;
            case "teacherPlaceholder": labels.TeacherPlaceholder = tooLong; break;
            case "selectionHint": labels.SelectionHint = tooLong; break;
            case "selectionWarning": labels.SelectionWarning = tooLong; break;
        }

        var dto = CreateValidSurveyDto(labels);

        var result = await validator.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains(fieldName));
    }

    [Test]
    public async Task Service_CompileAndGetQuestionnaires_RoundTripsInterfaceLabels()
    {
        var qRepo = new FakeQuestionnaireRepository();
        var evalRepo = new FakeEvaluationRepository();
        var whitelistRepo = new FakeWhitelistRepository();
        var service = CreateService(qRepo, evalRepo, whitelistRepo);

        var dto = CreateValidSurveyDto(new QuestionnaireInterfaceLabelsDTO
        {
            SelectionHeading = "  University Evaluation  ",
            SubjectLabel = "Study level",
            SubjectPlaceholder = "Select a study level",
            TeacherLabel = "University",
            TeacherPlaceholder = "Select a university",
            SelectionHint = "Select the study level and university to display the questionnaire.",
            SelectionWarning = "Please select the study level and university."
        });

        var createResult = await service.CompileAndSaveAsync(dto, "admin@example.com");
        createResult.Success.Should().BeTrue();
        qRepo.SavedSurvey.Should().NotBeNull();
        qRepo.SavedSurvey!.InterfaceLabels.Should().NotBeNull();
        qRepo.SavedSurvey.InterfaceLabels!.SelectionHeading.Should().Be("University Evaluation");
        qRepo.SavedSurvey.InterfaceLabels.SubjectLabel.Should().Be("Study level");
        qRepo.SavedSurvey.InterfaceLabels.TeacherLabel.Should().Be("University");

        var surveyId = qRepo.SavedSurvey.Id;
        evalRepo.Templates[surveyId.ToString()] = new QuestionnaireTemplate(
            surveyId.ToString(),
            qRepo.SavedSurvey.Title,
            qRepo.SavedSurvey.QuestionTemplates);

        var questionnaires = await service.GetQuestionnairesAsync(surveyId, "student@example.com");

        questionnaires.InterfaceLabels.Should().NotBeNull();
        questionnaires.InterfaceLabels!.SelectionHeading.Should().Be("University Evaluation");
        questionnaires.InterfaceLabels.SubjectLabel.Should().Be("Study level");
        questionnaires.InterfaceLabels.SubjectPlaceholder.Should().Be("Select a study level");
        questionnaires.InterfaceLabels.TeacherLabel.Should().Be("University");
        questionnaires.InterfaceLabels.TeacherPlaceholder.Should().Be("Select a university");
        questionnaires.InterfaceLabels.SelectionHint.Should().Be("Select the study level and university to display the questionnaire.");
        questionnaires.InterfaceLabels.SelectionWarning.Should().Be("Please select the study level and university.");
    }

    [Test]
    public async Task Service_CompileAndGetQuestionnaires_WithoutLabels_ReturnsNullInterfaceLabels()
    {
        var qRepo = new FakeQuestionnaireRepository();
        var evalRepo = new FakeEvaluationRepository();
        var whitelistRepo = new FakeWhitelistRepository();
        var service = CreateService(qRepo, evalRepo, whitelistRepo);

        var dto = CreateValidSurveyDto(interfaceLabels: null);

        var createResult = await service.CompileAndSaveAsync(dto, "admin@example.com");
        createResult.Success.Should().BeTrue();
        qRepo.SavedSurvey.Should().NotBeNull();
        qRepo.SavedSurvey!.InterfaceLabels.Should().BeNull();

        var surveyId = qRepo.SavedSurvey.Id;
        evalRepo.Templates[surveyId.ToString()] = new QuestionnaireTemplate(
            surveyId.ToString(),
            qRepo.SavedSurvey.Title,
            qRepo.SavedSurvey.QuestionTemplates);

        var questionnaires = await service.GetQuestionnairesAsync(surveyId, "student@example.com");

        questionnaires.InterfaceLabels.Should().BeNull();
    }

    [Test]
    public void JsonContract_DeserializesNewtonsoftRequest_AndSerializesCamelCaseResponse()
    {
        const string requestJson = """
        {
            "title": "Uni Survey",
            "interfaceLabels": {
                "selectionHeading": "University Feedback",
                "subjectLabel": "Study level",
                "subjectPlaceholder": "Select a study level",
                "teacherLabel": "University",
                "teacherPlaceholder": "Select a university",
                "selectionHint": "Choose study level and university.",
                "selectionWarning": "Missing study level or university."
            }
        }
        """;

        var deserialized = JsonConvert.DeserializeObject<CreateSurveyMetadataDTO>(requestJson);

        deserialized.Should().NotBeNull();
        deserialized!.InterfaceLabels.Should().NotBeNull();
        deserialized.InterfaceLabels!.SelectionHeading.Should().Be("University Feedback");
        deserialized.InterfaceLabels.SubjectLabel.Should().Be("Study level");
        deserialized.InterfaceLabels.SubjectPlaceholder.Should().Be("Select a study level");
        deserialized.InterfaceLabels.TeacherLabel.Should().Be("University");
        deserialized.InterfaceLabels.TeacherPlaceholder.Should().Be("Select a university");
        deserialized.InterfaceLabels.SelectionHint.Should().Be("Choose study level and university.");
        deserialized.InterfaceLabels.SelectionWarning.Should().Be("Missing study level or university.");

        var responseDto = new QuestionnairesDTO
        {
            Class = "GroupA",
            InterfaceLabels = deserialized.InterfaceLabels
        };

        var responseJson = System.Text.Json.JsonSerializer.Serialize(
            responseDto,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

        using var doc = JsonDocument.Parse(responseJson);
        var labelsElem = doc.RootElement.GetProperty("interfaceLabels");
        labelsElem.GetProperty("selectionHeading").GetString().Should().Be("University Feedback");
        labelsElem.GetProperty("subjectLabel").GetString().Should().Be("Study level");
        labelsElem.GetProperty("subjectPlaceholder").GetString().Should().Be("Select a study level");
        labelsElem.GetProperty("teacherLabel").GetString().Should().Be("University");
        labelsElem.GetProperty("teacherPlaceholder").GetString().Should().Be("Select a university");
        labelsElem.GetProperty("selectionHint").GetString().Should().Be("Choose study level and university.");
        labelsElem.GetProperty("selectionWarning").GetString().Should().Be("Missing study level or university.");
    }

    private static QuestionnaireService CreateService(
        FakeQuestionnaireRepository qRepo,
        FakeEvaluationRepository evalRepo,
        FakeWhitelistRepository whitelistRepo)
    {
        return new QuestionnaireService(
            qRepo,
            evalRepo,
            new CreateSurveyMetadataValidator(),
            whitelistRepo,
            Options.Create(new AuthorizationOptions
            {
                RequireStudentWhiteList = false,
                UseUniversalStudentGroup = false
            }));
    }

    private static CreateSurveyMetadataDTO CreateValidSurveyDto(QuestionnaireInterfaceLabelsDTO? interfaceLabels) =>
        new()
        {
            Title = "University Survey",
            StartDate = DateTime.UtcNow.AddHours(1),
            EndDate = DateTime.UtcNow.AddDays(7),
            StudentSets =
            [
                new StudentSetDTO
                {
                    SetId = "GroupA",
                    StudentEmails = ["student@example.com"]
                }
            ],
            QuestionTemplates =
            [
                new QuestionTemplateDTO
                {
                    Question = "How satisfied are you with the program?",
                    Type = QuestionType.LikertScaleOneToFive,
                    Category = "General"
                }
            ],
            Teachers =
            [
                new MetaTeacherDTO
                {
                    Email = "uni@example.com",
                    Name = "Example University"
                }
            ],
            CreationParams =
            [
                new QuestionnaireCreationParamDTO
                {
                    TeacherEmail = "uni@example.com",
                    SubjectName = "BSc",
                    StudentSetIds = ["GroupA"]
                }
            ],
            InterfaceLabels = interfaceLabels
        };

    private sealed class FakeQuestionnaireRepository : IQuestionnaireRepository
    {
        public SurveyMetadata? SavedSurvey { get; private set; }
        public Dictionary<string, Questionnaire> Questionnaires { get; } = new();

        public Task CompileAndSaveAsync(SurveyMetadata metadata)
        {
            SavedSurvey = metadata;

            foreach (var param in metadata.CreationParams)
            {
                foreach (var setId in param.StudentSetIds)
                {
                    var set = metadata.StudentSets.FirstOrDefault(s => s.SetId == setId);
                    if (set is null) continue;

                    foreach (var studentEmail in set.StudentEmails)
                    {
                        var id = $"{studentEmail}_{param.TeacherEmail}_{param.SubjectName}_{metadata.Id}";
                        Questionnaires[id] = new Questionnaire
                        {
                            Id = id,
                            Status = false,
                            SurveyId = metadata.Id.ToString(),
                            TeacherEmail = param.TeacherEmail,
                            StudentEmail = studentEmail,
                            SubjectName = param.SubjectName,
                            QuestionnaireResults = []
                        };
                    }
                }
            }

            return Task.CompletedTask;
        }

        public Task<SurveyMetadata?> GetSurveyMetadataAsync(Guid surveyId) =>
            Task.FromResult(SavedSurvey?.Id == surveyId ? SavedSurvey : null);

        public Task<Questionnaire?> GetQuestionnaireByIdAsync(string id) =>
            Task.FromResult(Questionnaires.TryGetValue(id, out var q) ? q : null);

        public Task<bool> DeleteSurveyMetadataAsync(Guid id) => Task.FromResult(false);
        public Task<bool> DeleteQuestionnairesBySurveyIdAsync(Guid surveyId) => Task.FromResult(false);
        public Task<bool> DeleteQuestionTemplateBySurveyIdAsync(Guid surveyId) => Task.FromResult(false);
        public Task<List<SurveyMetadata>> GetSurveyMetadataForStudentAsync(string studentEmail) => Task.FromResult(new List<SurveyMetadata>());
        public Task<Questionnaire?> GetQuestionnaireByIdWithTrackingAsync(string id) => GetQuestionnaireByIdAsync(id);
        public Task<List<Questionnaire>> GetQuestionnairesForStudentAsync(Guid surveyId, string studentEmail) => Task.FromResult(new List<Questionnaire>());
        public Task<List<Questionnaire>> GetQuestionnairesByValidationTokenAsync(string validationToken) => Task.FromResult(new List<Questionnaire>());
        public Task<List<SurveyMetadata>> GetAllSurveyMetadata() => Task.FromResult(SavedSurvey is null ? new List<SurveyMetadata>() : new List<SurveyMetadata> { SavedSurvey });
        public Task UpdateQuestionnaireAsync(Questionnaire questionnaire) => Task.CompletedTask;
    }

    private sealed class FakeEvaluationRepository : IEvaluationRepository
    {
        public Dictionary<string, QuestionnaireTemplate> Templates { get; } = new();

        public Task<QuestionnaireTemplate?> GetQuestionTemplateBySurveyIdAsync(string surevyId) =>
            Task.FromResult(Templates.TryGetValue(surevyId, out var t) ? t : null);

        public Task<bool> UpdateOrSubmitQuestionnaire(Questionnaire newQuestionnaire, Questionnaire oldQuestionnaire) => Task.FromResult(true);
        public Task<Questionnaire?> GetQuestionnaireByIdAsync(string id) => Task.FromResult<Questionnaire?>(null);
        public Task<Questionnaire?> GetQuestionnaresByIdAsNoTrackingAsync(string id) => Task.FromResult<Questionnaire?>(null);
        public Task<DateTime?> GetEndDateBySurveyId(string surveyId) => Task.FromResult<DateTime?>(null);
    }

    private sealed class FakeWhitelistRepository : IWhitelistRepository
    {
        private StudentWhitelist _whitelist = new();
        public Task<IReadOnlyList<string>> GetStudentEmailsAsync(string id = "StudentWhitelist", CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>(_whitelist.StudentEmails.ToList());
        public Task<StudentWhitelist> GetStudentWhitelistAsync() => Task.FromResult(_whitelist);
        public Task UpdateStudentWhitelistAsync(StudentWhitelist studentWhitelist)
        {
            _whitelist = studentWhitelist;
            return Task.CompletedTask;
        }
    }
}
