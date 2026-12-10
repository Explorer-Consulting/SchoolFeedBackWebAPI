using Application.DTOs.Survey;
using FluentValidation;
using Application.Utils;
using FeedBackApp.Core.Model.Enum;

namespace Application.Validation.CreateValidation
{
    public class CreateSurveyMetadataValidator : AbstractValidator<CreateSurveyMetadataDTO>
    {
        public CreateSurveyMetadataValidator()
        {
            RuleFor(dto => dto.StartDate)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                    .WithMessage("Start date can not be empty")
                .Must(start => start.Kind == DateTimeKind.Utc)
                    .WithMessage("Start date must be in UTC.")
                .Must(start =>
                    SurveyTime.GetBucharestDate(start) >=
                    SurveyTime.GetBucharestDate(DateTime.UtcNow))
                    .WithMessage(
                        "Start date can not be in the past. Found: {PropertyValue}");

            RuleFor(dto => dto.EndDate)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                    .WithMessage("End date can not be empty")
                .Must(end => end.Kind == DateTimeKind.Utc)
                    .WithMessage("End date must be in UTC.")
                .Must(end => end > DateTime.UtcNow)
                    .WithMessage(
                        "End date must be a future date. Found: {PropertyValue}")
                .GreaterThan(dto => dto.StartDate)
                    .WithMessage("End date must be after start date.");
            RuleFor(dto => dto.StudentSets).NotEmpty().WithMessage("Student sets can not be empty");
            RuleForEach(dto => dto.StudentSets)
                .SetValidator(new StudentSetValidator());
            RuleFor(dto => dto.QuestionTemplates).NotEmpty().WithMessage("Question templates must be provided");
            RuleForEach(dto => dto.QuestionTemplates)
                .SetValidator(new QuestionTemplateValidator());
            RuleFor(dto => dto).Custom((dto, context) =>
            {
                var questions = dto.QuestionTemplates;
                if (questions is null) return;

                foreach (var child in questions.Where(q => q.Type == QuestionType.FilteredDropDown))
                {
                    var parentId = child.ParentQuestionId;

                    if (parentId is null ||
                        !parentId.StartsWith("q", StringComparison.Ordinal) ||
                        !int.TryParse(parentId.AsSpan(1), out var parentIndex) ||
                        parentIndex < 0 ||
                        parentIndex >= questions.Count)
                    {
                        context.AddFailure(nameof(dto.QuestionTemplates),
                            $"Filtered dropdown '{child.Question}' has an invalid parent question.");
                        continue;
                    }

                    var parent = questions[parentIndex];

                    if (parent.Type is not (QuestionType.DropDown or QuestionType.FilteredDropDown))
                    {
                        context.AddFailure(nameof(dto.QuestionTemplates),
                            $"The parent of filtered dropdown '{child.Question}' must be a dropdown question.");
                    }
                    else if (parent.AllowOther && !child.AllowOther)
                    {
                        context.AddFailure(nameof(dto.QuestionTemplates),
                            $"Filtered dropdown '{child.Question}' must allow Other because its parent " +
                            $"'{parent.Question}' allows Other.");
                    }
                }
            });
            RuleFor(dto => dto.Teachers).NotEmpty().WithMessage("Teacher list can not be empty");
            RuleForEach(dto => dto.Teachers)
                .SetValidator(new MetaTeacherValidator());
            RuleFor(dto => dto.CreationParams).NotEmpty().WithMessage("Creation params must be specified");
            RuleForEach(dto => dto.CreationParams)
                .SetValidator(new QuestionnaireCreationParamValidator());
            RuleFor(dto => dto).Custom((dto, context) =>
            {
                if (dto.Teachers == null || dto.CreationParams == null)
                    return;

                var teacherEmails = dto.Teachers
                    .Select(teacher => teacher.Email)
                    .ToHashSet(StringComparer.Ordinal);

                foreach (var param in dto.CreationParams)
                {
                    if (string.IsNullOrWhiteSpace(param.TeacherEmail))
                        continue;

                    if (!teacherEmails.Contains(param.TeacherEmail))
                    {
                        context.AddFailure(nameof(dto.CreationParams),
                            $"Teacher email '{param.TeacherEmail}' for subject '{param.SubjectName}' " +
                            "in the 'questionnaireCreationParams' worksheet does not match any email " +
                            "in the 'teachers' worksheet.");
                    }
                }
            });
        }
    }
}
