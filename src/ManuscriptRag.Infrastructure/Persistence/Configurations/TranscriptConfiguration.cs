using ManuscriptRag.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManuscriptRag.Infrastructure.Persistence.Configurations;

public class TranscriptConfiguration : IEntityTypeConfiguration<Transcript>
{
    public void Configure(EntityTypeBuilder<Transcript> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.FileName).IsRequired().HasMaxLength(500);
        builder.Property(t => t.MimeType).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Text).IsRequired();
        builder.Property(t => t.Language).HasMaxLength(100);
        builder.Property(t => t.DurationSeconds);
        builder.Property(t => t.CreatedAt).IsRequired();
    }
}