using FeedBackApp.Core.ReportCompilerUtils.Localization;
using FeedBackApp.Core.ReportCompilerUtils.StatisticalEvaluationModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace FeedBackApp.Core.ReportCompilerUtils.ReportComponentsModels
{
    public sealed class DateReportComponent(DateEvaluationData dataSource, ReportTexts texts)
        : ReportComponent<DateEvaluationData>(dataSource, texts)
    {
        public override void Compose(IContainer container)
        {
            var d = DataSource;
            var count = d.Answers.IsDefaultOrEmpty ? 0 : d.Answers.Length;

            container.PaddingHorizontal(28).PaddingVertical(18).Column(col =>
            {
                col.Spacing(10);

                col.Item().Text(d.QuestionStatement).FontSize(18).SemiBold().FontColor(Colors.Grey.Darken4);

                col.Item().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken2));
                    t.Span($"{Texts.ResponseCount}: ");
                    t.Span(count.ToString(CultureInfo.InvariantCulture)).SemiBold();
                });

                col.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten3);

                if (count == 0)
                {
                    col.Item().Border(1).BorderColor(Colors.Blue.Medium).Padding(12)
                        .Text(Texts.NoValidAnswers)
                        .FontSize(11.5f).FontColor(Colors.Grey.Darken2);
                    return;
                }

                col.Item().Text(t =>
                {
                    t.Span($"{Texts.EarliestDate}: "); t.Span(d.Earliest is { } earliest ? Texts.FormatDate(earliest) : "-").SemiBold();
                    t.Span($"   {Texts.LatestDate}: "); t.Span(d.Latest is { } latest ? Texts.FormatDate(latest) : "-").SemiBold();
                });

                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.RelativeColumn(); c.ConstantColumn(60); });
                    foreach (var (date, n) in d.Frequencies)
                    {
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(6).Text(Texts.FormatDate(date));
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(6).AlignRight().Text(Texts.DateCount(n));
                    }
                });
            });
        }
    }
}