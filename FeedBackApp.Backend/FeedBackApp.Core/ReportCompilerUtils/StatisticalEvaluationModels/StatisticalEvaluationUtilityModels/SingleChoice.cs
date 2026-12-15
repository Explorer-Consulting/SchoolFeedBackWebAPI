namespace FeedBackApp.Core.ReportCompilerUtils.StatisticalEvaluationModels.StatisticalEvaluationUtilityModels
{
    /// <summary>
    /// Kinds of single choice questions.
    /// </summary>
    public enum SingleChoice
    {
        /// <summary>
        /// Regular single choice question with predefined options.
        /// <para>
        /// Example: "Which class did you like the most?" – options: "Mathematics", "Physics", "Biology".
        /// The distribution of the answers is shown as counts and percentages.
        /// </para>
        /// </summary>
        REGULAR,

        /// <summary>
        /// Single choice question that also allows a custom free-text answer ("Other").
        /// <para>
        /// Example: "Which subject do you miss from the curriculum?" – respondents may type their own option.
        /// These answers are listed without a statistical distribution.
        /// </para>
        /// </summary>
        CUSTOM
    }
}
