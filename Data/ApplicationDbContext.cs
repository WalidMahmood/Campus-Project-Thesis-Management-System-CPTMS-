using CPTMS.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<ProjectTeam> ProjectTeams { get; set; } = null!;
        public DbSet<TeamMembership> TeamMemberships { get; set; } = null!;
        public DbSet<Project> Projects { get; set; } = null!;
        public DbSet<Proposal> Proposals { get; set; } = null!;
        public DbSet<ProposalReview> ProposalReviews { get; set; } = null!;
        public DbSet<Milestone> Milestones { get; set; } = null!;
        public DbSet<EligibilityRule> EligibilityRules { get; set; } = null!;
        public DbSet<Topic> Topics { get; set; } = null!;
        public DbSet<FacultyProfile> FacultyProfiles { get; set; } = null!;
        public DbSet<SupervisorPreference> SupervisorPreferences { get; set; } = null!;
        public DbSet<SupervisorAssignment> SupervisorAssignments { get; set; } = null!;
        public DbSet<Notification> Notifications { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Configure Team - Memberships relation
            builder.Entity<TeamMembership>()
                .HasOne(tm => tm.Team)
                .WithMany(t => t.Members)
                .HasForeignKey(tm => tm.TeamId)
                .OnDelete(DeleteBehavior.Cascade);

            // Configure Team - Projects relation
            builder.Entity<Project>()
                .HasOne(p => p.Team)
                .WithMany(t => t.Projects)
                .HasForeignKey(p => p.TeamId)
                .OnDelete(DeleteBehavior.Restrict);

            // Configure Project - Proposals relation
            builder.Entity<Proposal>()
                .HasOne(pr => pr.Project)
                .WithMany(p => p.Proposals)
                .HasForeignKey(pr => pr.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            // A project cannot have two proposals with the same version number
            builder.Entity<Proposal>()
                .HasIndex(pr => new { pr.ProjectId, pr.VersionNo })
                .IsUnique();

            builder.Entity<Proposal>()
                .HasOne(pr => pr.SubmittedBy)
                .WithMany()
                .HasForeignKey(pr => pr.SubmittedById)
                .OnDelete(DeleteBehavior.Restrict);

            // Configure Proposal - Reviews relation
            builder.Entity<ProposalReview>()
                .HasOne(r => r.Reviewer)
                .WithMany()
                .HasForeignKey(r => r.ReviewerId)
                .OnDelete(DeleteBehavior.Restrict);

            // Configure Project - Milestones relation
            builder.Entity<Milestone>()
                .HasOne(m => m.Project)
                .WithMany(p => p.Milestones)
                .HasForeignKey(m => m.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            // Configure Topic - FacultyOwner relation
            builder.Entity<Topic>()
                .HasOne(t => t.FacultyOwner)
                .WithMany()
                .HasForeignKey(t => t.FacultyOwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            // Configure FacultyProfile - User relation (one profile per faculty member)
            builder.Entity<FacultyProfile>()
                .HasIndex(fp => fp.UserId)
                .IsUnique();

            builder.Entity<FacultyProfile>()
                .HasOne(fp => fp.User)
                .WithMany()
                .HasForeignKey(fp => fp.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // One project per team
            builder.Entity<Project>()
                .HasIndex(p => p.TeamId)
                .IsUnique();

            // Configure Milestone - prerequisite Milestone relation
            builder.Entity<Milestone>()
                .HasOne(m => m.DependsOn)
                .WithMany()
                .HasForeignKey(m => m.DependsOnMilestoneId)
                .OnDelete(DeleteBehavior.Restrict);

            // Configure SupervisorPreference relations (a team lists each supervisor once)
            builder.Entity<SupervisorPreference>()
                .HasIndex(sp => new { sp.TeamId, sp.SupervisorId })
                .IsUnique();

            builder.Entity<SupervisorPreference>()
                .HasOne(sp => sp.Supervisor)
                .WithMany()
                .HasForeignKey(sp => sp.SupervisorId)
                .OnDelete(DeleteBehavior.Restrict);

            // Configure SupervisorAssignment relations
            builder.Entity<SupervisorAssignment>()
                .HasOne(sa => sa.Supervisor)
                .WithMany()
                .HasForeignKey(sa => sa.SupervisorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<SupervisorAssignment>()
                .HasOne(sa => sa.AssignedBy)
                .WithMany()
                .HasForeignKey(sa => sa.AssignedById)
                .OnDelete(DeleteBehavior.Restrict);

            // A reminder with the same key is stored once per user
            builder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.DedupeKey })
                .IsUnique();
        }

        public static async Task SeedRolesAndAdminAsync(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var logger = serviceProvider.GetRequiredService<ILogger<ApplicationDbContext>>();

            string[] roles = { "Student", "Supervisor", "Evaluator", "Coordinator", "Administrator" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    var roleResult = await roleManager.CreateAsync(new IdentityRole(role));
                    if (!roleResult.Succeeded)
                    {
                        logger.LogWarning("Failed to create role {Role}: {Errors}", role, string.Join(", ", roleResult.Errors.Select(e => e.Description)));
                    }
                }
            }

            async Task SeedUserAsync(ApplicationUser newUser, string password, string roleName)
            {
                var existing = await userManager.FindByEmailAsync(newUser.Email!);
                if (existing != null) return;

                var createResult = await userManager.CreateAsync(newUser, password);
                if (!createResult.Succeeded)
                {
                    logger.LogWarning("Failed to seed user {Email}: {Errors}", newUser.Email, string.Join(", ", createResult.Errors.Select(e => e.Description)));
                    return;
                }

                var addRoleResult = await userManager.AddToRoleAsync(newUser, roleName);
                if (!addRoleResult.Succeeded)
                {
                    logger.LogWarning("Failed to assign role {Role} to {Email}: {Errors}", roleName, newUser.Email, string.Join(", ", addRoleResult.Errors.Select(e => e.Description)));
                }
            }

            // Seed Demo Coordinator (Faculty Admin)
            await SeedUserAsync(new ApplicationUser
            {
                UserName = "coordinator@cptms.edu",
                Email = "coordinator@cptms.edu",
                FullName = "Mr. Soumya Swagata Biswas",
                Department = "Computer Science and Engineering",
                Designation = "Assistant Professor & Coordinator",
                UserRole = "Coordinator",
                EmailConfirmed = true
            }, "Admin@123456", "Coordinator");

            // Seed Demo Students
            await SeedUserAsync(new ApplicationUser
            {
                UserName = "student@cptms.edu",
                Email = "student@cptms.edu",
                FullName = "Walid Mahmood",
                Department = "Computer Science and Engineering",
                StudentIdNumber = "22201456",
                CGPA = 3.85,
                Semester = 10,
                CompletedCredits = 110,
                UserRole = "Student",
                EmailConfirmed = true
            }, "Student@123456", "Student");

            await SeedUserAsync(new ApplicationUser
            {
                UserName = "student2@cptms.edu",
                Email = "student2@cptms.edu",
                FullName = "Sabab Al Saba",
                Department = "Computer Science and Engineering",
                StudentIdNumber = "24101529",
                CGPA = 3.70,
                Semester = 9,
                CompletedCredits = 98,
                UserRole = "Student",
                EmailConfirmed = true
            }, "Student@123456", "Student");

            await SeedUserAsync(new ApplicationUser
            {
                UserName = "student3@cptms.edu",
                Email = "student3@cptms.edu",
                FullName = "Demo Student Three",
                Department = "Computer Science and Engineering",
                StudentIdNumber = "20000003",
                CGPA = 3.55,
                Semester = 11,
                CompletedCredits = 118,
                UserRole = "Student",
                EmailConfirmed = true
            }, "Student@123456", "Student");

            // Seed Demo Ineligible Student (useful for testing F5 eligibility rejections)
            await SeedUserAsync(new ApplicationUser
            {
                UserName = "ineligible@cptms.edu",
                Email = "ineligible@cptms.edu",
                FullName = "Junior Undergrad Test Student",
                Department = "Computer Science and Engineering",
                StudentIdNumber = "24301999",
                CGPA = 2.20,
                Semester = 5,
                CompletedCredits = 54,
                UserRole = "Student",
                EmailConfirmed = true
            }, "Student@123456", "Student");

            // Seed Demo Supervisors
            await SeedUserAsync(new ApplicationUser
            {
                UserName = "supervisor@cptms.edu",
                Email = "supervisor@cptms.edu",
                FullName = "Dr. Academic Supervisor",
                Department = "Computer Science and Engineering",
                Designation = "Associate Professor",
                MaxSupervisionCapacity = 5,
                ResearchInterests = "Software Engineering, Distributed Systems, ML",
                UserRole = "Supervisor",
                EmailConfirmed = true
            }, "Supervisor@123456", "Supervisor");

            await SeedUserAsync(new ApplicationUser
            {
                UserName = "supervisor2@cptms.edu",
                Email = "supervisor2@cptms.edu",
                FullName = "Dr. Nadia Rahman",
                Department = "Computer Science and Engineering",
                Designation = "Assistant Professor",
                MaxSupervisionCapacity = 4,
                ResearchInterests = "Computer Vision, NLP, Healthcare AI",
                UserRole = "Supervisor",
                EmailConfirmed = true
            }, "Supervisor@123456", "Supervisor");

            // Seed Default Eligibility Rules (F5)
            // Based on the BRACU CSE undergraduate thesis policy v3.0 (March 2025).
            // The policy gives no minimum semester, so MinSemester is 1.
            var seedContext = serviceProvider.GetRequiredService<ApplicationDbContext>();
            if (!await seedContext.EligibilityRules.AnyAsync())
            {
                seedContext.EligibilityRules.AddRange(
                    new EligibilityRule
                    {
                        Name = "CSE Final Year Project Eligibility",
                        ProjectType = "Project",
                        Department = "Computer Science and Engineering",
                        MinTeamSize = 1,
                        MaxTeamSize = 5,
                        MinSemester = 1,
                        MinCgpa = 2.00,
                        MinCompletedCredits = 75,
                        RequireSameDepartment = true,
                        IsActive = true,
                        UpdatedAt = DateTime.UtcNow
                    },
                    new EligibilityRule
                    {
                        Name = "CSE Undergraduate Thesis Eligibility",
                        ProjectType = "Thesis",
                        Department = "Computer Science and Engineering",
                        MinTeamSize = 1,
                        MaxTeamSize = 5,
                        MinSemester = 1,
                        MinCgpa = 3.00,
                        MinCompletedCredits = 75,
                        RequireSameDepartment = true,
                        IsActive = true,
                        UpdatedAt = DateTime.UtcNow
                    }
                );
                await seedContext.SaveChangesAsync();
            }

            // Seed Sample Topics (F2 - Topic Discovery)
            if (!await seedContext.Topics.AnyAsync())
            {
                var supervisor1 = await userManager.FindByEmailAsync("supervisor@cptms.edu");
                var supervisor2 = await userManager.FindByEmailAsync("supervisor2@cptms.edu");

                if (supervisor1 != null && supervisor2 != null)
                {
                    seedContext.Topics.AddRange(
                        new Topic
                        {
                            Title = "AI-Powered Crop Disease Detection",
                            Description = "Design and evaluate a convolutional neural network pipeline that identifies common crop diseases from leaf images and provides treatment guidance to small-scale farmers through a lightweight web dashboard.",
                            Domain = "Artificial Intelligence",
                            RequiredSkills = "Python, TensorFlow, OpenCV, Flask",
                            ProjectType = "Project",
                            Capacity = 3,
                            CurrentAssignedCount = 1,
                            IsAvailable = true,
                            FacultyOwnerId = supervisor2.Id
                        },
                        new Topic
                        {
                            Title = "Zero-Trust Session Management for University Portals",
                            Description = "Investigate zero-trust authentication patterns and prototype a session-management layer that continuously validates device posture, user behaviour, and least-privilege access for a campus portal.",
                            Domain = "Cybersecurity",
                            RequiredSkills = "C#, ASP.NET Core Identity, OAuth 2.0, SQL",
                            ProjectType = "Thesis",
                            Capacity = 2,
                            CurrentAssignedCount = 0,
                            IsAvailable = true,
                            FacultyOwnerId = supervisor1.Id
                        },
                        new Topic
                        {
                            Title = "Explainable Clinical Decision Support for Dengue Triage",
                            Description = "Build and explain a machine-learning triage model for dengue patients using tabular clinical data, with SHAP-based explanations reviewed against physician judgement.",
                            Domain = "Data Science",
                            RequiredSkills = "Python, scikit-learn, SHAP, Pandas",
                            ProjectType = "Thesis",
                            Capacity = 1,
                            CurrentAssignedCount = 1,
                            IsAvailable = true,
                            FacultyOwnerId = supervisor2.Id
                        },
                        new Topic
                        {
                            Title = "Smart Campus Navigation and Room Booking App",
                            Description = "Develop a mobile-first campus companion that combines indoor navigation, live room occupancy, and booking workflows for students and faculty.",
                            Domain = "Web & Distributed Systems",
                            RequiredSkills = "Flutter, REST APIs, ASP.NET Core, SQLite",
                            ProjectType = "Project",
                            Capacity = 4,
                            CurrentAssignedCount = 2,
                            IsAvailable = true,
                            FacultyOwnerId = supervisor1.Id
                        },
                        new Topic
                        {
                            Title = "Blockchain-Based Academic Credential Verification",
                            Description = "Examine decentralized identity standards and prototype a verifiable-credential registry that allows employers to validate university certificates without contacting the registrar.",
                            Domain = "Cybersecurity",
                            RequiredSkills = "Solidity, Ethereum, Web3.js, Cryptography",
                            ProjectType = "Thesis",
                            Capacity = 2,
                            CurrentAssignedCount = 0,
                            IsAvailable = false,
                            FacultyOwnerId = supervisor2.Id
                        },
                        new Topic
                        {
                            Title = "Distributed Log Analytics Dashboard for Campus Services",
                            Description = "Create an observability dashboard that ingests application logs from multiple campus services, detects anomalies, and visualises service health for the IT operations team.",
                            Domain = "Software Engineering",
                            RequiredSkills = "C#, EF Core, SQL Server, Grafana, Docker",
                            ProjectType = "Project",
                            Capacity = 3,
                            CurrentAssignedCount = 1,
                            IsAvailable = true,
                            FacultyOwnerId = supervisor1.Id
                        });

                    await seedContext.SaveChangesAsync();
                }
            }

            // Seed Faculty Profiles (F3 - Faculty Supervision Capacity & Interests)
            if (!await seedContext.FacultyProfiles.AnyAsync())
            {
                async Task SeedFacultyProfileAsync(string email, int declaredLoad, int approvedLimit, int currentLoad, string eligibility)
                {
                    var user = await userManager.FindByEmailAsync(email);
                    if (user == null) return;
                    if (await seedContext.FacultyProfiles.AnyAsync(p => p.UserId == user.Id)) return;

                    seedContext.FacultyProfiles.Add(new FacultyProfile
                    {
                        UserId = user.Id,
                        Department = user.Department,
                        ResearchInterests = string.IsNullOrWhiteSpace(user.ResearchInterests)
                            ? "Not specified"
                            : user.ResearchInterests,
                        EligibilityConditions = eligibility,
                        MaxSupervisionLoad = declaredLoad,
                        ApprovedCapacityLimit = approvedLimit,
                        CurrentSupervisionLoad = currentLoad,
                        UpdatedAt = DateTime.UtcNow
                    });
                }

                await SeedFacultyProfileAsync("supervisor@cptms.edu", 4, 5, 1,
                    "Minimum CGPA 3.2; completed CSE370 and CSE470.");
                await SeedFacultyProfileAsync("supervisor2@cptms.edu", 3, 4, 1,
                    "Minimum CGPA 3.0; strong Python and data-analysis background.");

                await seedContext.SaveChangesAsync();
            }

            // Seed teams at three workflow stages so each Sprint 2 feature can be tested on its own.
            // The current loads seeded above match the two assignments created here.
            if (!await seedContext.ProjectTeams.AnyAsync())
            {
                var coordinator = await userManager.FindByEmailAsync("coordinator@cptms.edu");
                var firstSupervisor = await userManager.FindByEmailAsync("supervisor@cptms.edu");
                var secondSupervisor = await userManager.FindByEmailAsync("supervisor2@cptms.edu");

                async Task<ProjectTeam?> SeedTeamAsync(string teamName, params (string Email, string FullName, string StudentId)[] students)
                {
                    var team = new ProjectTeam { Name = teamName, IsApproved = true, IsLocked = true };
                    foreach (var (email, fullName, studentId) in students)
                    {
                        await SeedUserAsync(new ApplicationUser
                        {
                            UserName = email,
                            Email = email,
                            FullName = fullName,
                            StudentIdNumber = studentId,
                            CGPA = 3.40,
                            Semester = 10,
                            CompletedCredits = 105,
                            UserRole = "Student",
                            EmailConfirmed = true
                        }, "Student@123456", "Student");

                        var user = await userManager.FindByEmailAsync(email);
                        if (user == null) return null;

                        bool isLeader = team.Members.Count == 0;
                        if (isLeader) team.CreatedByStudentId = user.Id;
                        team.Members.Add(new TeamMembership
                        {
                            StudentId = user.Id,
                            MembershipRole = isLeader ? "Leader" : "Member",
                            Status = "Accepted",
                            InitiatedBy = "Leader",
                            RespondedAt = DateTime.UtcNow
                        });
                    }

                    seedContext.ProjectTeams.Add(team);
                    await seedContext.SaveChangesAsync();
                    return team;
                }

                async Task SeedProjectAsync(ProjectTeam? team, string title, string status, ApplicationUser? supervisor)
                {
                    if (team == null || supervisor == null || coordinator == null) return;

                    var project = new Project
                    {
                        TeamId = team.TeamId,
                        Title = title,
                        Type = team.ProjectType,
                        Status = status,
                        SupervisorId = supervisor.Id
                    };
                    seedContext.Projects.Add(project);
                    if (status == ProjectStatuses.Approved)
                    {
                        seedContext.Milestones.AddRange(ProjectStages.Create(project, DateTime.UtcNow.Date));
                    }
                    seedContext.SupervisorAssignments.Add(new SupervisorAssignment
                    {
                        Project = project,
                        SupervisorId = supervisor.Id,
                        AssignedById = coordinator.Id,
                        DecisionNote = "Seeded demo assignment."
                    });
                    await seedContext.SaveChangesAsync();
                }

                // Approved team that still needs a supervisor (F4)
                await SeedTeamAsync("Demo Team Unassigned",
                    ("demo1@cptms.edu", "Demo Leader One", "20000011"),
                    ("demo2@cptms.edu", "Demo Member Two", "20000012"));

                // Supervisor assigned, proposal not written yet (F7 to F10)
                var draftTeam = await SeedTeamAsync("Demo Team Draft",
                    ("demo3@cptms.edu", "Demo Leader Three", "20000013"),
                    ("demo4@cptms.edu", "Demo Member Four", "20000014"));
                await SeedProjectAsync(draftTeam, "Smart Campus Navigation", ProjectStatuses.Draft, firstSupervisor);

                // Proposal approved, ready for a milestone plan (F12, F14)
                var approvedTeam = await SeedTeamAsync("Demo Team Approved",
                    ("demo5@cptms.edu", "Demo Leader Five", "20000015"),
                    ("demo6@cptms.edu", "Demo Member Six", "20000016"));
                await SeedProjectAsync(approvedTeam, "Clinic Queue Management System", ProjectStatuses.Approved, secondSupervisor);
            }
        }
    }
}
