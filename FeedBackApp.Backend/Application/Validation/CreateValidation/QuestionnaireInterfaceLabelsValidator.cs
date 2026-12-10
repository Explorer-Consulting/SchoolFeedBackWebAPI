using Application.DTOs.Questionnaire;
using FeedBackApp.Core.Model;
using FluentValidation;

namespace Application.Validation.CreateValidation
{
    public class QuestionnaireInterfaceLabelsValidator : AbstractValidator<QuestionnaireInterfaceLabelsDTO>
    {
        public QuestionnaireInterfaceLabelsValidator()
        {
            RuleFor(x => x.SelectionHeading)
                .Must(BeWithinMaxLength)
                .WithMessage($"Interface label 'selectionHeading' cannot exceed {QuestionnaireInterfaceLabels.MaxLabelLength} characters.");

            RuleFor(x => x.SubjectLabel)
                .Must(BeWithinMaxLength)
                .WithMessage($"Interface label 'subjectLabel' cannot exceed {QuestionnaireInterfaceLabels.MaxLabelLength} characters.");

            RuleFor(x => x.SubjectPlaceholder)
                .Must(BeWithinMaxLength)
                .WithMessage($"Interface label 'subjectPlaceholder' cannot exceed {QuestionnaireInterfaceLabels.MaxLabelLength} characters.");

            RuleFor(x => x.TeacherLabel)
                .Must(BeWithinMaxLength)
                .WithMessage($"Interface label 'teacherLabel' cannot exceed {QuestionnaireInterfaceLabels.MaxLabelLength} characters.");

            RuleFor(x => x.TeacherPlaceholder)
                .Must(BeWithinMaxLength)
                .WithMessage($"Interface label 'teacherPlaceholder' cannot exceed {QuestionnaireInterfaceLabels.MaxLabelLength} characters.");

            RuleFor(x => x.SelectionHint)
                .Must(BeWithinMaxLength)
                .WithMessage($"Interface label 'selectionHint' cannot exceed {QuestionnaireInterfaceLabels.MaxLabelLength} characters.");

            RuleFor(x => x.SelectionWarning)
                .Must(BeWithinMaxLength)
                .WithMessage($"Interface label 'selectionWarning' cannot exceed {QuestionnaireInterfaceLabels.MaxLabelLength} characters.");
        }

        private static bool BeWithinMaxLength(string? value) =>
            string.IsNullOrWhiteSpace(value) || value.Trim().Length <= QuestionnaireInterfaceLabels.MaxLabelLength;
    }
}
