using ManuscriptRag.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManuscriptRag.Infrastructure.Persistence.Configurations;

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.HasKey(d => d.Id);
        builder.Property(d => d.FileName).IsRequired().HasMaxLength(500);
        builder.Property(d => d.ImagePath).IsRequired().HasMaxLength(1000);
        builder.Property(d => d.ExtractedText);
        builder.Property(d => d.ContentHash).HasMaxLength(64);
        builder.HasIndex(d => d.ContentHash).IsUnique();
        builder.Property(d => d.Status).HasConversion<string>();
        builder.Property(d => d.CreatedAt).IsRequired();
        builder.Property(d => d.ProcessedAt);

        builder.Ignore(d => d.Chunks);
    }
}
