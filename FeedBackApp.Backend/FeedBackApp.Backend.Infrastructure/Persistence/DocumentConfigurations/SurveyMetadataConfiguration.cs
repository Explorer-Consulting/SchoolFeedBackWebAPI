using FeedBackApp.Core.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FeedBackApp.Backend.Infrastructure.Persistence.DocumentConfigurations;

public sealed class SurveyMetadataConfiguration : IEntityTypeConfiguration<SurveyMetadata>
{
    public required string ContainerName { get; init; }

    public void Configure(EntityTypeBuilder<SurveyMetadata> builder)
    {
        builder.ToContainer(ContainerName);

        builder.HasKey(x => x.Id);
        builder.HasPartitionKey(x => x.Id);

        builder.Property(x => x.Id)
            .ToJsonProperty("id")
            .ValueGeneratedNever();

        builder.Property(x => x.Title)
            .ToJsonProperty("title")
            .IsRequired();

        builder.Property(x => x.StartDate).ToJsonProperty("startDate");
        builder.Property(x => x.EndDate).ToJsonProperty("endDate");
        builder.Property(x => x.RequireValidation).ToJsonProperty("requireValidation");
        builder.Property(x => x.CreatedByEmail).ToJsonProperty("createdByEmail");

        builder.HasDiscriminator<string>("DocumentType")
            .HasValue("Survey");

        // StudentSets (owned collection)
        builder.OwnsMany(x => x.StudentSets, ss =>
        {
            ss.ToJsonProperty("studentSets");

            ss.Property(p => p.SetId).ToJsonProperty("setId").IsRequired();

            ss.Property(p => p.StudentEmails).ToJsonProperty("studentEmails");
        });

        // QuestionTemplates (owned collection)
        builder.OwnsMany(x => x.QuestionTemplates, qt =>
        {
            qt.ToJsonProperty("questionTemplates");

            qt.Property(p => p.Id).ToJsonProperty("id").IsRequired();
            qt.Property(p => p.Question).ToJsonProperty("question").IsRequired();
            qt.Property(p => p.Type).ToJsonProperty("type");
            qt.Property(p => p.Category).ToJsonProperty("category").IsRequired();
            qt.Property(p => p.Description).ToJsonProperty("description");
            qt.Property(p => p.AnswerOptions).ToJsonProperty("answerOptions");
            qt.Property(p => p.MaxSelections).ToJsonProperty("maxSelections");
            qt.Property(p => p.ParentQuestionId).ToJsonProperty("parentQuestionId");
            qt.OwnsMany(p => p.DropDownItems, item =>
            {
                item.ToJsonProperty("dropDownItems");
                item.Property(p => p.Id)
                    .ToJsonProperty("id")
                    .IsRequired();
                item.Property(p => p.Label)
                    .ToJsonProperty("label")
                    .IsRequired();
                item.Property(p => p.ParentId)
                    .ToJsonProperty("parentId");
            });

            qt.OwnsOne(p => p.Dependency, dep =>
            {
                dep.ToJsonProperty("dependency");
                dep.Property(d => d.Id).ToJsonProperty("id");
                dep.Property(d => d.AnswerConditions).ToJsonProperty("answerConditions");
            });
        });

        // Teachers (owned collection)
        builder.OwnsMany(x => x.Teachers, t =>
        {
            t.ToJsonProperty("teachers");
            t.Property(p => p.Email).ToJsonProperty("email").IsRequired();
            t.Property(p => p.Name).ToJsonProperty("name").IsRequired();
        });

        // CreationParams (owned collection)
        builder.OwnsMany(x => x.CreationParams, cp =>
        {
            cp.ToJsonProperty("creationParams");

            cp.Property(p => p.TeacherEmail).ToJsonProperty("teacherEmail").IsRequired();
            cp.Property(p => p.SubjectName).ToJsonProperty("subjectName").IsRequired();
            cp.Property(p => p.StudentSetIds).ToJsonProperty("studentSetIds");
        });

        // InterfaceLabels (optional owned object)
        builder.OwnsOne(x => x.InterfaceLabels, il =>
        {
            il.ToJsonProperty("interfaceLabels");

            il.Property(p => p.SelectionHeading).ToJsonProperty("selectionHeading");
            il.Property(p => p.SubjectLabel).ToJsonProperty("subjectLabel");
            il.Property(p => p.SubjectPlaceholder).ToJsonProperty("subjectPlaceholder");
            il.Property(p => p.TeacherLabel).ToJsonProperty("teacherLabel");
            il.Property(p => p.TeacherPlaceholder).ToJsonProperty("teacherPlaceholder");
            il.Property(p => p.SelectionHint).ToJsonProperty("selectionHint");
            il.Property(p => p.SelectionWarning).ToJsonProperty("selectionWarning");
        });
    }
}
