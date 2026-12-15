using FeedBackApp.Core.ReportCompilerUtils.Localization;
using FeedBackApp.Core.ReportCompilerUtils.StatisticalEvaluationModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace FeedBackApp.Core.ReportCompilerUtils.ReportComponentsModels
{
    public sealed class DropDownReportComponent(
        DropDownEvaluationData dataSource,
        ReportTexts texts)
        : ReportComponent<DropDownEvaluationData>(dataSource, texts)
    {
        public override void Compose(IContainer container)
        {
            var data = DataSource;

            container
                .PaddingHorizontal(28)
                .PaddingVertical(18)
                .Column(column =>
                {
                    column.Spacing(10);

                    column.Item()
                        .Text(data.QuestionStatement)
                        .FontSize(18)
                        .SemiBold();

                    column.Item()
                        .Text($"{Texts.ValidResponseCount}: {data.ValidAnswerCount.ToString(CultureInfo.InvariantCulture)}")
                        .FontSize(10);

                    if (data.UnknownAnswerCount > 0)
                    {
                        column.Item()
                            .Text(
                                $"{Texts.UnknownOptionResponseCount}: " +
                                data.UnknownAnswerCount.ToString(CultureInfo.InvariantCulture))
                            .FontSize(10);
                    }

                    column.Item()
                        .LineHorizontal(1)
                        .LineColor(Colors.Grey.Lighten3);

                    if (data.ValidAnswerCount == 0)
                    {
                        column.Item()
                            .Text(Texts.NoValidAnswers);

                        return;
                    }

                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.ConstantColumn(60);
                            columns.ConstantColumn(70);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Padding(6)
                                .Text(Texts.DropDownItem).SemiBold();

                            header.Cell().Padding(6).AlignRight()
                                .Text(Texts.Count).SemiBold();

                            header.Cell().Padding(6).AlignRight()
                                .Text(Texts.Share).SemiBold();
                        });

                        foreach (var item in data.Items)
                        {
                            int count = data.Frequencies[item.Id];
                            double percent = data.RelativeFrequencies[item.Id];

                            table.Cell().Padding(6)
                                .Text(item.Label);

                            table.Cell().Padding(6).AlignRight()
                                .Text(count.ToString(CultureInfo.InvariantCulture));

                            table.Cell().Padding(6).AlignRight()
                                .Text(percent.ToString("0.0", CultureInfo.InvariantCulture) + "%");
                        }
                    });
                });
        }
    }
}