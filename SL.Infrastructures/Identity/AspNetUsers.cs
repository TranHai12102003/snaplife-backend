using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations.Schema;
using SL.Domain.Entities;

namespace SL.Infrastructures.Identity
{
    public class AspNetUsers : IdentityUser
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? AvatarUrl { get; set; }
        public string? CoverImageUrl { get; set; }
        public bool? Sex { get; set; }
        public DateOnly? Birthday { get; set; }
        public string? Address { get; set; }
        public string? Bio { get; set; }
        public bool IsPrivate { get; set; } = false;
        public bool IsVerified { get; set; } = false;
        public int FollowersCount { get; set; } = 0;
        public int FollowingCount { get; set; } = 0;
        public int PostsCount { get; set; } = 0;
        public DateTime? CreatedDate { get; set; } = DateTime.UtcNow;
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedDate { get; set; }
        public string? UpdatedBy { get; set; }
        public bool? IsActive { get; set; } = true;

        [NotMapped]
        public string FullName => $"{FirstName} {LastName}".Trim();

        public AppUser ToAppUser() => new()
        {
            Id = Id,
            UserName = UserName,
            Email = Email,
            FirstName = FirstName,
            LastName = LastName,
            AvatarUrl = AvatarUrl,
            CoverImageUrl = CoverImageUrl,
            Sex = Sex,
            Birthday = Birthday,
            Address = Address,
            Bio = Bio,
            IsPrivate = IsPrivate,
            IsVerified = IsVerified,
            FollowersCount = FollowersCount,
            FollowingCount = FollowingCount,
            PostsCount = PostsCount,
            CreatedDate = CreatedDate,
            CreatedBy = CreatedBy,
            UpdatedDate = UpdatedDate,
            UpdatedBy = UpdatedBy,
            IsActive = IsActive
        };
    }
}
