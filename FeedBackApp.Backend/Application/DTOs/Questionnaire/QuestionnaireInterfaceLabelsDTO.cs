using Newtonsoft.Json;

namespace Application.DTOs.Questionnaire
{
    public class QuestionnaireInterfaceLabelsDTO
    {
        [JsonProperty("selectionHeading")]
        public string? SelectionHeading { get; set; }

        [JsonProperty("subjectLabel")]
        public string? SubjectLabel { get; set; }

        [JsonProperty("subjectPlaceholder")]
        public string? SubjectPlaceholder { get; set; }

        [JsonProperty("teacherLabel")]
        public string? TeacherLabel { get; set; }

        [JsonProperty("teacherPlaceholder")]
        public string? TeacherPlaceholder { get; set; }

        [JsonProperty("selectionHint")]
        public string? SelectionHint { get; set; }

        [JsonProperty("selectionWarning")]
        public string? SelectionWarning { get; set; }
    }
}
