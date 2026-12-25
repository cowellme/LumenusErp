using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace LumenusErp.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : IdentityDbContext<ApplicationUser>(options)
    {
        public DbSet<MediaFile> MediaFiles => Set<MediaFile>();

        // English Studio
        public DbSet<StudioSlot> Slots => Set<StudioSlot>();
        public DbSet<FamilyLink> Families => Set<FamilyLink>();
        public DbSet<StudioNotice> Notices => Set<StudioNotice>();
        public DbSet<StudioEntry> StudioEntries => Set<StudioEntry>();
        public DbSet<EnglishProfile> EnglishProfiles => Set<EnglishProfile>();
        public DbSet<EnglishGroup> EnglishGroups => Set<EnglishGroup>();
        public DbSet<EnglishGroupMember> EnglishGroupMembers => Set<EnglishGroupMember>();
        public DbSet<EnglishProgram> EnglishPrograms => Set<EnglishProgram>();
        public DbSet<EnglishLesson> EnglishLessons => Set<EnglishLesson>();
        public DbSet<EnglishLessonLibrary> EnglishLessonLibraries => Set<EnglishLessonLibrary>();
        public DbSet<EnglishLessonBlock> EnglishLessonBlocks => Set<EnglishLessonBlock>();
        public DbSet<EnglishLessonProgress> EnglishLessonProgress => Set<EnglishLessonProgress>();
        public DbSet<EnglishTest> EnglishTests => Set<EnglishTest>();
        public DbSet<EnglishQuestion> EnglishQuestions => Set<EnglishQuestion>();
        public DbSet<EnglishTestResult> EnglishTestResults => Set<EnglishTestResult>();
        public DbSet<EnglishHomework> EnglishHomework => Set<EnglishHomework>();
        public DbSet<EnglishSubmission> EnglishSubmissions => Set<EnglishSubmission>();
        public DbSet<EnglishWord> EnglishWords => Set<EnglishWord>();
        public DbSet<EnglishEvent> EnglishEvents => Set<EnglishEvent>();
        public DbSet<EnglishMessage> EnglishMessages => Set<EnglishMessage>();
        public DbSet<EnglishActivity> EnglishActivities => Set<EnglishActivity>();
        public DbSet<EnglishMaterial> EnglishMaterials => Set<EnglishMaterial>();
        public DbSet<EnglishFavorite> EnglishFavorites => Set<EnglishFavorite>();
        public DbSet<EnglishBooking> EnglishBookings => Set<EnglishBooking>();

        // Добавьте этот метод, если нужно переопределить конфигурацию
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.Entity<StudioSlot>().HasIndex(x => new { x.TeacherId, x.Start }).IsUnique();
            builder.Entity<StudioSlot>().HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.TeacherId);
            builder.Entity<StudioSlot>().HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.StudentId);
            builder.Entity<FamilyLink>().HasKey(x => new { x.ParentId, x.StudentId });
            builder.Entity<FamilyLink>().HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.StudentId);
            builder.Entity<FamilyLink>().HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ParentId);
            builder.Entity<StudioNotice>().HasIndex(x => new { x.Recipient, x.Created });
            builder.Entity<StudioEntry>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
                e.HasIndex(x => new { x.StudentId, x.Day });
                e.Property(x => x.Note).HasMaxLength(300);
                e.Property(x => x.Kind).HasMaxLength(24);
            });

            builder.Entity<ApplicationUser>();

            builder.Entity<MediaFile>(e =>
            {
                e.Property(m => m.OriginalName).HasMaxLength(255);
                e.Property(m => m.ContentType).HasMaxLength(100);
                e.Property(m => m.StoredName).HasMaxLength(100);
            });

            ConfigureEnglish(builder);
        }

        private static void ConfigureEnglish(ModelBuilder builder)
        {
            builder.Entity<EnglishProfile>(e =>
            {
                e.HasKey(p => p.UserId);
                e.HasOne(p => p.User).WithOne().HasForeignKey<EnglishProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(p => p.Teacher).WithMany().HasForeignKey(p => p.TeacherId).OnDelete(DeleteBehavior.SetNull);
                e.HasIndex(p => p.TeacherId);
                e.Property(p => p.FirstName).HasMaxLength(100);
                e.Property(p => p.LastName).HasMaxLength(100);
                e.Property(p => p.City).HasMaxLength(100);
                e.Property(p => p.TimeZone).HasMaxLength(64);
                e.Property(p => p.Goal).HasMaxLength(300);
                e.Property(p => p.Interests).HasMaxLength(300);
                e.Property(p => p.Bio).HasMaxLength(2000);
                e.Property(p => p.Level).HasMaxLength(50);
                e.Property(p => p.TeacherNotes).HasMaxLength(5000);
                e.Property(p => p.TeacherComment).HasMaxLength(2000);
            });

            builder.Entity<EnglishGroup>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(g => g.TeacherId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(g => g.TeacherId);
                e.Property(g => g.Name).HasMaxLength(200);
                e.Property(g => g.Level).HasMaxLength(50);
                e.Property(g => g.Schedule).HasMaxLength(200);
                e.Property(g => g.Description).HasMaxLength(1000);
            });

            builder.Entity<EnglishGroupMember>(e =>
            {
                e.HasKey(m => new { m.GroupId, m.StudentId });
                e.HasOne(m => m.Group).WithMany(g => g.Members).HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(m => m.Student).WithMany().HasForeignKey(m => m.StudentId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(m => m.StudentId);
            });

            builder.Entity<EnglishProgram>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.TeacherId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(p => p.TeacherId);
                e.Property(p => p.Title).HasMaxLength(200);
                e.Property(p => p.Level).HasMaxLength(50);
                e.Property(p => p.Description).HasMaxLength(1000);
            });

            builder.Entity<EnglishLesson>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(l => l.TeacherId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(l => l.Program).WithMany().HasForeignKey(l => l.ProgramId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(l => l.Photo).WithMany().HasForeignKey(l => l.PhotoMediaId).OnDelete(DeleteBehavior.SetNull);
                e.HasIndex(l => new { l.TeacherId, l.Order });
                e.HasIndex(l => l.PhotoMediaId);
                e.Property(l => l.Title).HasMaxLength(200);
                e.Property(l => l.Summary).HasMaxLength(1000);
                e.Property(l => l.Topic).HasMaxLength(50);
                e.Property(l => l.Level).HasMaxLength(50);
                e.Property(l => l.Color).HasMaxLength(20);
                e.Property(l => l.VideoUrl).HasMaxLength(1000);
                e.Property(l => l.LibraryTagIds).HasMaxLength(2000);
            });

            builder.Entity<EnglishLessonLibrary>(e =>
            {
                e.HasKey(x => x.TeacherId);
                e.HasOne<ApplicationUser>().WithOne().HasForeignKey<EnglishLessonLibrary>(x => x.TeacherId).OnDelete(DeleteBehavior.Cascade);
                e.Property(x => x.FoldersJson).HasMaxLength(20000);
                e.Property(x => x.TagsJson).HasMaxLength(10000);
            });

            builder.Entity<EnglishLessonBlock>(e =>
            {
                e.HasOne(b => b.Lesson).WithMany(l => l.Blocks).HasForeignKey(b => b.LessonId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(b => new { b.LessonId, b.Order });
                e.Property(b => b.Type).HasMaxLength(50);
                e.Property(b => b.Text).HasMaxLength(20000);
            });

            builder.Entity<EnglishLessonProgress>(e =>
            {
                e.HasKey(p => new { p.StudentId, p.LessonId });
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(p => p.Lesson).WithMany().HasForeignKey(p => p.LessonId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(p => p.LessonId);
                e.Property(p => p.Notes).HasMaxLength(10000);
                e.Property(p => p.Reflection).HasMaxLength(100);
            });

            builder.Entity<EnglishTest>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.TeacherId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(t => t.Lesson).WithMany().HasForeignKey(t => t.LessonId).OnDelete(DeleteBehavior.SetNull);
                e.HasIndex(t => t.TeacherId);
                e.Property(t => t.Title).HasMaxLength(200);
                e.Property(t => t.Description).HasMaxLength(1000);
            });

            builder.Entity<EnglishQuestion>(e =>
            {
                e.HasOne(q => q.Test).WithMany(t => t.Questions).HasForeignKey(q => q.TestId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(q => new { q.TestId, q.Order });
                e.Property(q => q.Text).HasMaxLength(1000);
                e.Property(q => q.Correct).HasMaxLength(300);
                e.Property(q => q.Explanation).HasMaxLength(1000);
            });

            builder.Entity<EnglishTestResult>(e =>
            {
                e.HasOne(r => r.Test).WithMany().HasForeignKey(r => r.TestId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(r => r.Student).WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(r => new { r.StudentId, r.CreatedAt });
                e.HasIndex(r => r.TestId);
            });

            builder.Entity<EnglishHomework>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(h => h.TeacherId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(h => h.Lesson).WithMany().HasForeignKey(h => h.LessonId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(h => h.Group).WithMany().HasForeignKey(h => h.GroupId).OnDelete(DeleteBehavior.SetNull);
                e.HasIndex(h => new { h.TeacherId, h.CreatedAt });
                e.Property(h => h.Title).HasMaxLength(200);
                e.Property(h => h.Instruction).HasMaxLength(5000);
            });

            builder.Entity<EnglishSubmission>(e =>
            {
                e.HasOne(s => s.Homework).WithMany(h => h.Submissions).HasForeignKey(s => s.HomeworkId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(s => s.Student).WithMany().HasForeignKey(s => s.StudentId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(s => new { s.StudentId, s.SubmittedAt });
                e.HasIndex(s => new { s.HomeworkId, s.Status });
                e.Property(s => s.Text).HasMaxLength(20000);
                e.Property(s => s.Status).HasMaxLength(20);
                e.Property(s => s.Comment).HasMaxLength(5000);
            });

            builder.Entity<EnglishWord>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(w => w.StudentId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(w => new { w.StudentId, w.CreatedAt });
                e.Property(w => w.Word).HasMaxLength(200);
                e.Property(w => w.Translation).HasMaxLength(300);
                e.Property(w => w.Example).HasMaxLength(1000);
            });

            builder.Entity<EnglishEvent>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.OwnerId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.StudentId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(v => v.Group).WithMany().HasForeignKey(v => v.GroupId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(v => new { v.OwnerId, v.StartsAt });
                e.HasIndex(v => v.StudentId);
                e.HasIndex(v => v.GroupId);
                e.Property(v => v.Title).HasMaxLength(200);
                e.Property(v => v.Kind).HasMaxLength(50);
                e.Property(v => v.Link).HasMaxLength(1000);
                e.Property(v => v.Notes).HasMaxLength(2000);
            });

            builder.Entity<EnglishMessage>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.FromId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.ToId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(m => new { m.FromId, m.ToId, m.CreatedAt });
                e.HasIndex(m => new { m.ToId, m.ReadAt });
                e.Property(m => m.Text).HasMaxLength(4000);
            });

            builder.Entity<EnglishActivity>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(a => new { a.StudentId, a.CreatedAt });
                e.Property(a => a.Kind).HasMaxLength(20);
            });

            builder.Entity<EnglishMaterial>(e =>
            {
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.TeacherId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(m => m.TeacherId);
                e.Property(m => m.Title).HasMaxLength(200);
                e.Property(m => m.Category).HasMaxLength(50);
                e.Property(m => m.Level).HasMaxLength(50);
                e.Property(m => m.Description).HasMaxLength(1000);
                e.Property(m => m.Content).HasMaxLength(20000);
                e.Property(m => m.Url).HasMaxLength(1000);
            });

            builder.Entity<EnglishFavorite>(e =>
            {
                e.HasKey(f => new { f.StudentId, f.MaterialId });
                e.HasOne<ApplicationUser>().WithMany().HasForeignKey(f => f.StudentId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(f => f.Material).WithMany().HasForeignKey(f => f.MaterialId).OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<EnglishBooking>(e =>
            {
                e.HasIndex(b => b.CreatedAt);
                e.Property(b => b.Name).HasMaxLength(200);
                e.Property(b => b.Contact).HasMaxLength(200);
                e.Property(b => b.Message).HasMaxLength(2000);
            });
        }
    }
}
