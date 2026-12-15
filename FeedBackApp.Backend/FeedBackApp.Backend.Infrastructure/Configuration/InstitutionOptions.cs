namespace FeedBackApp.Backend.Infrastructure.Configuration
{
    public sealed class InstitutionOptions
    {
        public string DisplayName { get; set; } = string.Empty;

        public bool IsInstitutionEvaluation { get; set; } = false;

        public string EvaluationAspect { get; set; } = string.Empty;

        public string TechnicalEmail { get; set; } = string.Empty;

    }
}