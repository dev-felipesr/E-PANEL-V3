using E_PANEL.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace E_PANEL.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostVote> PostVotes => Set<PostVote>();
    public DbSet<PostComment> PostComments => Set<PostComment>();
    public DbSet<PostReaction> PostReactions => Set<PostReaction>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<ComplaintVote> ComplaintVotes => Set<ComplaintVote>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<PostVote>()
            .HasIndex(v => new { v.PostId, v.UserId })
            .IsUnique();

        builder.Entity<ComplaintVote>()
            .HasIndex(v => new { v.ComplaintId, v.UserId })
            .IsUnique();

        builder.Entity<PostReaction>()
            .HasIndex(r => new { r.PostId, r.UserId })
            .IsUnique();

        builder.Entity<PostComment>()
            .HasIndex(c => new { c.PostId, c.CreatedAt });

        builder.Entity<PostReaction>()
            .HasIndex(r => new { r.PostId, r.Emoji });

        builder.Entity<Post>()
            .HasIndex(p => new { p.EtecNumber, p.Score, p.CreatedAt });

        builder.Entity<Complaint>()
            .HasIndex(c => new { c.EtecNumber, c.Score, c.CreatedAt });

        builder.Entity<Post>()
            .HasOne(p => p.Author)
            .WithMany()
            .HasForeignKey(p => p.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<PostComment>()
            .HasOne(c => c.Post)
            .WithMany(p => p.Comments)
            .HasForeignKey(c => c.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<PostComment>()
            .HasOne(c => c.Author)
            .WithMany()
            .HasForeignKey(c => c.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<PostReaction>()
            .HasOne(r => r.Post)
            .WithMany(p => p.Reactions)
            .HasForeignKey(r => r.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<PostReaction>()
            .HasOne(r => r.User)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Complaint>()
            .HasOne(c => c.Author)
            .WithMany()
            .HasForeignKey(c => c.AuthorId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Entity<Post>()
            .Property(p => p.Score)
            .HasDefaultValue(0);

        builder.Entity<PostReaction>()
            .Property(r => r.Emoji)
            .HasMaxLength(16);

        builder.Entity<Complaint>()
            .Property(c => c.Score)
            .HasDefaultValue(0);
    }
}
