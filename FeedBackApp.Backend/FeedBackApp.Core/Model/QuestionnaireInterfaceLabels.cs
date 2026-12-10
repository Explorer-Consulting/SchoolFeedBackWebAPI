namespace FeedBackApp.Core.Model
{
    public class QuestionnaireInterfaceLabels
    {
        public const int MaxLabelLength = 200;

        public string? SelectionHeading { get; set; }
        public string? SubjectLabel { get; set; }
        public string? SubjectPlaceholder { get; set; }
        public string? TeacherLabel { get; set; }
        public string? TeacherPlaceholder { get; set; }
        public string? SelectionHint { get; set; }
        public string? SelectionWarning { get; set; }

        public bool IsEmpty() =>
            string.IsNullOrWhiteSpace(SelectionHeading) &&
            string.IsNullOrWhiteSpace(SubjectLabel) &&
            string.IsNullOrWhiteSpace(SubjectPlaceholder) &&
            string.IsNullOrWhiteSpace(TeacherLabel) &&
            string.IsNullOrWhiteSpace(TeacherPlaceholder) &&
            string.IsNullOrWhiteSpace(SelectionHint) &&
            string.IsNullOrWhiteSpace(SelectionWarning);
    }
}
