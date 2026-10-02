using ManuscriptRag.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManuscriptRag.Infrastructure.Persistence.Configurations;

public class ChunkConfiguration : IEntityTypeConfiguration<DocumentChunk>
{
    public void Configure(EntityTypeBuilder<DocumentChunk> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.DocumentId).IsRequired();
        builder.Property(c => c.Text).IsRequired();
        builder.Property(c => c.ChunkIndex).IsRequired();
        builder.Property(c => c.StartChar).IsRequired();
        builder.Property(c => c.EndChar).IsRequired();

        builder.Ignore(c => c.Embedding);

        builder.HasOne<Document>()
            .WithMany()
            .HasForeignKey(c => c.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
