using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.BlobStoring.Database.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using STNG.EntityFrameworkCore.FileManagement;

namespace STNG.EntityFrameworkCore;

[ReplaceDbContext(typeof(IIdentityDbContext))]
[ConnectionStringName("Default")]
public partial class STNGDbContext :
    AbpDbContext<STNGDbContext>,
    IIdentityDbContext
{
    public DbSet<STNG.Parents.Parent> Parents { get; set; }
    public DbSet<STNG.Authentication.EmailVerificationOtp> EmailVerificationOtps { get; set; }
    public DbSet<STNG.FileManagement.FileAsset> FileAssets { get; set; }
    public DbSet<STNG.FileManagement.FileReference> FileReferences { get; set; }
    public DbSet<STNG.Families.Family> Families { get; set; }
    public DbSet<STNG.Families.FamilyMember> FamilyMembers { get; set; }
    public DbSet<STNG.Families.OwnershipTransfer> OwnershipTransfers { get; set; }
    public DbSet<STNG.Families.FamilyMembershipHistory> FamilyMembershipHistory { get; set; }
    public DbSet<STNG.Families.FamilyJoinCredential> FamilyJoinCredentials { get; set; }
    public DbSet<STNG.Families.FamilyJoinRequest> FamilyJoinRequests { get; set; }


    public DbSet<STNG.Lessons.LibraryClass> LibraryClasses => Set<STNG.Lessons.LibraryClass>();
    public DbSet<STNG.Lessons.LibrarySubject> LibrarySubjects => Set<STNG.Lessons.LibrarySubject>();
    public DbSet<STNG.Lessons.LessonStudyRecord> LessonStudyRecords => Set<STNG.Lessons.LessonStudyRecord>();
    public DbSet<STNG.Lessons.PdfLessonImport> PdfLessonImports => Set<STNG.Lessons.PdfLessonImport>();
    public DbSet<STNG.Lessons.QuestionGeneration> QuestionGenerations => Set<STNG.Lessons.QuestionGeneration>();
    public DbSet<STNG.Lessons.SelfStudyAccess> SelfStudyAccess => Set<STNG.Lessons.SelfStudyAccess>();
    public DbSet<STNG.Missions.ChildMissionAssignment> MissionAssignments => Set<STNG.Missions.ChildMissionAssignment>();
    public DbSet<STNG.Wallet.UsagePermit> UsagePermits => Set<STNG.Wallet.UsagePermit>();
    public DbSet<STNG.Wallet.PermitReservation> PermitReservations => Set<STNG.Wallet.PermitReservation>();
    public DbSet<STNG.Wallet.WalletEntry> WalletEntries => Set<STNG.Wallet.WalletEntry>();
    public DbSet<STNG.Missions.MissionRewardRequest> MissionRewardRequests => Set<STNG.Missions.MissionRewardRequest>();
    public DbSet<STNG.Assessments.LessonAttempt> LessonAttempts => Set<STNG.Assessments.LessonAttempt>();
    public DbSet<STNG.Lessons.LessonTutorSession> TutorSessions => Set<STNG.Lessons.LessonTutorSession>();
    public DbSet<STNG.Lessons.LessonTutorMessage> TutorMessages => Set<STNG.Lessons.LessonTutorMessage>();
    public DbSet<STNG.Lessons.Lesson> Lessons => Set<STNG.Lessons.Lesson>();
    public DbSet<STNG.Lessons.LessonRevision> LessonRevisions => Set<STNG.Lessons.LessonRevision>();

    #region Entities from the modules

    /* Notice: We only implemented IIdentityProDbContext 
     * and replaced them for this DbContext. This allows you to perform JOIN
     * queries for the entities of these modules over the repositories easily. You
     * typically don't need that for other modules. But, if you need, you can
     * implement the DbContext interface of the needed module and use ReplaceDbContext
     * attribute just like IIdentityProDbContext .
     *
     * More info: Replacing a DbContext of a module ensures that the related module
     * uses this DbContext on runtime. Otherwise, it will use its own DbContext class.
     */

    // Identity
    public DbSet<IdentityUser> Users { get; set; }
    public DbSet<IdentityRole> Roles { get; set; }
    public DbSet<IdentityClaimType> ClaimTypes { get; set; }
    public DbSet<OrganizationUnit> OrganizationUnits { get; set; }
    public DbSet<IdentitySecurityLog> SecurityLogs { get; set; }
    public DbSet<IdentityLinkUser> LinkUsers { get; set; }
    public DbSet<IdentityUserDelegation> UserDelegations { get; set; }
    public DbSet<IdentitySession> Sessions { get; set; }

    #endregion

    public STNGDbContext(DbContextOptions<STNGDbContext> options)
        : base(options)
    {

    }

    public DbSet<STNG.ChildDevices.ChildPairingRequest> ChildPairingRequests => Set<STNG.ChildDevices.ChildPairingRequest>();
    public DbSet<STNG.ChildDevices.ChildDeviceSession> ChildDeviceSessions => Set<STNG.ChildDevices.ChildDeviceSession>();
    public DbSet<STNG.ChildDevices.ChildDevice> ChildDevices => Set<STNG.ChildDevices.ChildDevice>();
    public DbSet<STNG.Children.ChildProfile> ChildProfiles => Set<STNG.Children.ChildProfile>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        /* Include modules to your migration db context */

        builder.ConfigurePermissionManagement();
        builder.ConfigureSettingManagement();
        builder.ConfigureBackgroundJobs();
        builder.ConfigureAuditLogging();
        builder.ConfigureFeatureManagement();
        builder.ConfigureIdentity();
        builder.ConfigureOpenIddict();
        builder.ConfigureBlobStoring();
        builder.ApplyConfiguration(new PdfLessonImportConfiguration());
        builder.ApplyConfiguration(new QuestionGenerationConfiguration());
        builder.ApplyConfiguration(new SelfStudyAccessConfiguration());
        builder.ConfigureMissions();
        builder.Entity<STNG.Wallet.UsagePermit>(b =>
        {
            b.ToTable(STNGConsts.DbTablePrefix + "UsagePermits", STNGConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasOne<STNG.Children.ChildProfile>().WithMany().HasForeignKey(x => x.ChildId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.ChildId).IsUnique().HasFilter("[Active] = 1");
            b.HasIndex(x => new { x.ChildId, x.RequestId }).IsUnique();
        });
        builder.Entity<STNG.Wallet.PermitReservation>(b =>
        {
            b.ToTable(STNGConsts.DbTablePrefix + "PermitReservations", STNGConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasOne<STNG.Wallet.UsagePermit>().WithMany().HasForeignKey(x => x.PermitId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.PermitId, x.LotId }).IsUnique();
        });
        builder.Entity<STNG.Wallet.WalletEntry>(b =>
        {
            b.ToTable(STNGConsts.DbTablePrefix + "WalletEntries", STNGConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Reason).HasMaxLength(512);
            b.HasOne<STNG.Children.ChildProfile>().WithMany().HasForeignKey(x => x.ChildId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.FamilyId,x.ChildId,x.RequestId,x.LotId }).IsUnique();
        });
        builder.ApplyConfiguration(new LessonAttemptConfiguration());
        builder.ApplyConfiguration(new AttemptAnswerConfiguration());
        builder.ApplyConfiguration(new AttemptResultConfiguration());
        builder.ConfigureLibraryMetadata();
        builder.ApplyConfiguration<STNG.Lessons.LessonTutorSession>(new LessonTutorConfiguration());
        builder.ApplyConfiguration<STNG.Lessons.LessonTutorMessage>(new LessonTutorConfiguration());
        builder.ApplyConfiguration(new LessonConfiguration());
        builder.ApplyConfiguration(new LessonRevisionConfiguration());
        builder.ApplyConfiguration(new ParentConfiguration());
        builder.ApplyConfiguration(new ChildProfileConfiguration());
        builder.ApplyConfiguration(new ChildPairingRequestConfiguration());
        builder.ApplyConfiguration(new ChildDeviceConfiguration());
        builder.ApplyConfiguration(new ChildDeviceSessionConfiguration());
        builder.ApplyConfiguration(new EmailVerificationOtpConfiguration());
        builder.ApplyConfiguration(new FileAssetConfiguration());
        builder.ApplyConfiguration(new FileReferenceConfiguration());
        builder.ApplyConfiguration(new FamilyConfiguration());
        builder.ApplyConfiguration(new FamilyMemberConfiguration());
        builder.ApplyConfiguration(new OwnershipTransferConfiguration());
        builder.ApplyConfiguration(new FamilyMembershipHistoryConfiguration());
        builder.ApplyConfiguration(new FamilyJoinCredentialConfiguration());
        builder.ApplyConfiguration(new FamilyJoinRequestConfiguration());
        // Host-only application: prevent concurrent registrations with the same email.
        builder.Entity<IdentityUser>().HasIndex(x => x.NormalizedEmail).IsUnique()
            .HasFilter("[IsDeleted] = 0 AND [TenantId] IS NULL");

        /* Configure your own tables/entities inside here */

        //builder.Entity<YourEntity>(b =>
        //{
        //    b.ToTable(STNGConsts.DbTablePrefix + "YourEntities", STNGConsts.DbSchema);
        //    b.ConfigureByConvention(); //auto configure for the base class props
        //    //...
        //});
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await SaveFamilyChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 } &&
            exception.Entries.Any(entry => entry.Entity is STNG.Parents.Parent or STNG.Authentication.EmailVerificationOtp or IdentityUser))
        {
            // A race that passed the application check still loses at the unique constraint.
            throw new AbpDbConcurrencyException("A concurrent account operation conflicted. Retry the request.", exception);
        }
    }
}
