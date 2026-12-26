using Caliber.Domain.Problems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Caliber.Infrastructure.Configurations;

/// <summary>Table ProblemSkills: what a question asks for.</summary>
internal sealed class ProblemSkillConfiguration : IEntityTypeConfiguration<ProblemSkill>
{
    /// <summary>Column that points to the question.</summary>
    public const string ForeignKey = "ProblemId";

    public void Configure(EntityTypeBuilder<ProblemSkill> builder)
    {
        builder.ToTable("ProblemSkills");
        builder.Property(skill => skill.Id).ValueGeneratedNever();
        builder.Property<Guid>(ForeignKey);
        builder.Property(skill => skill.Name).HasMaxLength(Skill.MaxLength);
    }
}

/// <summary>Table AssessmentQuestionSkills: what a question asks for inside one assessment.</summary>
internal sealed class QuestionSkillConfiguration : IEntityTypeConfiguration<QuestionSkill>
{
    /// <summary>Column that points to the question of the assessment.</summary>
    public const string ForeignKey = "AssessmentQuestionId";

    public void Configure(EntityTypeBuilder<QuestionSkill> builder)
    {
        builder.ToTable("AssessmentQuestionSkills");
        builder.Property(skill => skill.Id).ValueGeneratedNever();
        builder.Property<Guid>(ForeignKey);
        builder.Property(skill => skill.Name).HasMaxLength(Skill.MaxLength);
    }
}
