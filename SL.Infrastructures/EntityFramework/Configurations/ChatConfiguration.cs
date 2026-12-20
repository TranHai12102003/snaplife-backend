using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SL.Domain.Entities;
using SL.Infrastructures.Identity;

namespace SL.Infrastructures.EntityFramework.Configurations
{
    public class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
    {
        public void Configure(EntityTypeBuilder<Conversation> builder)
        {
            builder.ToTable("Conversations");

            builder.Property(c => c.DirectKey)
                .HasMaxLength(200);

            builder.Property(c => c.LastMessagePreview)
                .HasMaxLength(250);

            builder.Property(c => c.LastSenderId)
                .HasMaxLength(450);

            builder.HasIndex(c => c.DirectKey)
                .IsUnique()
                .HasFilter("[DirectKey] IS NOT NULL");

            builder.HasIndex(c => c.LastMessageAt);
        }
    }

    public class ConversationParticipantConfiguration : IEntityTypeConfiguration<ConversationParticipant>
    {
        public void Configure(EntityTypeBuilder<ConversationParticipant> builder)
        {
            builder.ToTable("ConversationParticipants");

            builder.Property(p => p.UserId)
                .IsRequired()
                .HasMaxLength(450);

            builder.HasOne(p => p.Conversation)
                .WithMany(c => c.Participants)
                .HasForeignKey(p => p.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne<AspNetUsers>()
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(p => new { p.ConversationId, p.UserId })
                .IsUnique();

            builder.HasIndex(p => p.UserId);
        }
    }

    public class MessageConfiguration : IEntityTypeConfiguration<Message>
    {
        public void Configure(EntityTypeBuilder<Message> builder)
        {
            builder.ToTable("Messages");

            builder.Property(m => m.SenderId)
                .IsRequired()
                .HasMaxLength(450);

            builder.Property(m => m.Content)
                .HasMaxLength(2000);

            builder.HasOne(m => m.Conversation)
                .WithMany(c => c.Messages)
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne<AspNetUsers>()
                .WithMany()
                .HasForeignKey(m => m.SenderId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(m => m.RepliedPost)
                .WithMany()
                .HasForeignKey(m => m.RepliedPostId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(m => m.File)
                .WithMany()
                .HasForeignKey(m => m.FileId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasIndex(m => new { m.ConversationId, m.Id });
            builder.HasIndex(m => new { m.ConversationId, m.CreatedDate });
        }
    }
}
