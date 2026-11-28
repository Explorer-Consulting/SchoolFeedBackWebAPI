using FeedBackApp.Core.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace FeedBackApp.Backend.Infrastructure.Persistence.DocumentConfigurations
{
    public sealed class DropDownSuggestionConfiguration : IEntityTypeConfiguration<DropDownSuggestion>
    {
        public required string ContainerName { get; init; }

        public void Configure(EntityTypeBuilder<DropDownSuggestion> builder)
        {
            builder.ToContainer(ContainerName);
            builder.HasKey(x => x.Id);
            builder.HasPartitionKey(x => x.Id);
            builder.Property(x => x.Id).ToJsonProperty("id").ValueGeneratedNever().IsRequired();

            builder.HasDiscriminator<string>("DocumentType").HasValue("DropDownSuggestion");

            builder.Property(x => x.SurveyId).ToJsonProperty("surveyId").IsRequired();
            builder.Property(x => x.QuestionId).ToJsonProperty("questionId").IsRequired();
            builder.Property(x => x.QuestionText).ToJsonProperty("questionText");
            builder.Property(x => x.ParentItemId).ToJsonProperty("parentItemId");
            builder.Property(x => x.QuestionnaireId).ToJsonProperty("questionnaireId").IsRequired();
            builder.Property(x => x.RawText).ToJsonProperty("rawText").IsRequired();
            builder.Property(x => x.NormalizedKey).ToJsonProperty("normalizedKey").IsRequired();
            builder.Property(x => x.Status).ToJsonProperty("status").HasConversion<string>();
            builder.Property(x => x.CreatedAt).ToJsonProperty("createdAt");
        }
    }
}
