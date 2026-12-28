using HireExpert.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HireExpert.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var environment = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        // Ensure pending migrations are applied
        await context.Database.MigrateAsync();

        // 1. Seed Roles
        string[] roleNames = { Roles.Admin, Roles.Recruiter, Roles.Candidate };
        foreach (var roleName in roleNames)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }

        // 2. Seed initial Admin account if no admin exists
        var adminEmail = configuration["AdminSeed:Email"] ?? Environment.GetEnvironmentVariable("HIREEXPERT_ADMIN_EMAIL") ?? "admin@hireexpert.com";
        var adminFullName = configuration["AdminSeed:FullName"] ?? "System Administrator";
        var adminPassword = Environment.GetEnvironmentVariable("HIREEXPERT_ADMIN_PASSWORD");
        if (string.IsNullOrWhiteSpace(adminPassword))
        {
            adminPassword = configuration["AdminSeed:Password"];
        }

        var existingAdmins = await userManager.GetUsersInRoleAsync(Roles.Admin);
        if (existingAdmins.Count == 0)
        {
            if (string.IsNullOrWhiteSpace(adminPassword))
            {
                logger.LogWarning("No Admin account exists and no AdminSeed:Password or HIREEXPERT_ADMIN_PASSWORD was configured. Skipping automatic admin creation.");
            }
            else
            {
                var adminUser = await userManager.FindByEmailAsync(adminEmail);
                if (adminUser == null)
                {
                    adminUser = new ApplicationUser
                    {
                        UserName = adminEmail,
                        Email = adminEmail,
                        FullName = adminFullName,
                        EmailConfirmed = true,
                        IsActive = true,
                        CreatedAtUtc = DateTime.UtcNow
                    };

                    var result = await userManager.CreateAsync(adminUser, adminPassword);
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(adminUser, Roles.Admin);
                        logger.LogInformation("Initial administrator account created for {Email}.", adminEmail);
                    }
                    else
                    {
                        logger.LogError("Failed to create initial administrator account: {Errors}",
                            string.Join(", ", result.Errors.Select(e => e.Description)));
                    }
                }
                else
                {
                    await userManager.AddToRoleAsync(adminUser, Roles.Admin);
                }
            }
        }

        // 3. Seed standard Job Categories
        var defaultCategories = new List<(string Name, string Description, string Icon)>
        {
            ("Information Technology", "IT infrastructure, cloud operations, support, and systems engineering roles.", "bi-pc-display"),
            ("Software Development", "Full-stack, backend, frontend, mobile, and desktop software engineering roles.", "bi-code-slash"),
            ("Data Science", "Analytics, machine learning, AI engineering, and business intelligence positions.", "bi-bar-chart-line"),
            ("Cyber Security", "Security engineering, SOC analysis, penetration testing, and compliance roles.", "bi-shield-lock"),
            ("Finance", "Accounting, auditing, financial analysis, banking, and fintech opportunities.", "bi-cash-coin"),
            ("Marketing", "Digital marketing, SEO, content strategy, brand management, and growth roles.", "bi-megaphone"),
            ("Human Resources", "Talent acquisition, people operations, L&D, and HR leadership roles.", "bi-people"),
            ("Engineering", "Mechanical, electrical, civil, electronics, and industrial engineering roles.", "bi-gear-wide-connected"),
            ("Business Management", "Operations, project management, consulting, and business strategy positions.", "bi-briefcase"),
            ("Customer Support", "Client success, technical support, service desk, and account management roles.", "bi-headset")
        };

        foreach (var (name, desc, icon) in defaultCategories)
        {
            if (!await context.JobCategories.AnyAsync(c => c.Name == name))
            {
                context.JobCategories.Add(new JobCategory
                {
                    Name = name,
                    Description = desc,
                    IconClass = icon,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
        }
        await context.SaveChangesAsync();

        // 4. Development starter records (stored in real SQL Server tables, editable/deletable by Admin)
        // Only runs in Development when there are zero jobs and zero recruiters so fresh clones are explorable immediately.
        if (environment.IsDevelopment() && !await context.RecruiterProfiles.AnyAsync() && !await context.Jobs.AnyAsync())
        {
            var adminId = (await userManager.GetUsersInRoleAsync(Roles.Admin)).FirstOrDefault()?.Id;
            var categories = await context.JobCategories.ToDictionaryAsync(c => c.Name, c => c.Id);

            var rec1Email = "recruiter@novatech.example";
            var rec1 = new ApplicationUser
            {
                UserName = rec1Email,
                Email = rec1Email,
                FullName = "Ananya Sharma",
                MobileNumber = "9876543210",
                EmailConfirmed = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-18)
            };
            if ((await userManager.CreateAsync(rec1, "Recruiter@123")).Succeeded)
            {
                await userManager.AddToRoleAsync(rec1, Roles.Recruiter);
                var recProfile1 = new RecruiterProfile
                {
                    UserId = rec1.Id,
                    Designation = "Head of Talent Acquisition",
                    VerificationStatus = RecruiterVerificationStatus.Approved,
                    VerifiedAtUtc = DateTime.UtcNow.AddDays(-16),
                    VerifiedByAdminId = adminId,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-18)
                };
                context.RecruiterProfiles.Add(recProfile1);
                await context.SaveChangesAsync();

                var comp1 = new CompanyProfile
                {
                    RecruiterProfileId = recProfile1.Id,
                    CompanyName = "NovaTech Systems",
                    Website = "https://novatech.example",
                    Industry = "Information Technology",
                    CompanySize = "201-500 employees",
                    FoundedYear = 2016,
                    Address = "Cyber Park Tower B, Whitefield",
                    City = "Bengaluru",
                    State = "Karnataka",
                    Country = "India",
                    Description = "NovaTech Systems builds cloud-native enterprise software, developer tooling, and intelligent workflow platforms used by teams worldwide.",
                    ContactEmail = "careers@novatech.example",
                    ContactNumber = "080-4012-8900",
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-18)
                };
                context.CompanyProfiles.Add(comp1);
                await context.SaveChangesAsync();

                context.Jobs.AddRange(
                    new Job
                    {
                        RecruiterProfileId = recProfile1.Id,
                        CompanyProfileId = comp1.Id,
                        CategoryId = categories["Software Development"],
                        Title = "ASP.NET Core Full-Stack Developer",
                        NumberOfOpenings = 3,
                        EmploymentType = EmploymentType.FullTime,
                        WorkMode = WorkMode.Hybrid,
                        Description = "Design, build, and optimize scalable web applications using ASP.NET Core MVC, Entity Framework Core, SQL Server, and modern JavaScript.",
                        Responsibilities = "• Develop clean MVC controllers, Razor views, and REST APIs.\n• Optimize SQL Server queries and EF Core migrations.\n• Collaborate with UX designers and QA engineers during sprint releases.",
                        Qualifications = "• Bachelor's degree in Computer Science, BCA, MCA, or related field.\n• Strong proficiency in C#, ASP.NET Core, HTML5, CSS3, and SQL.",
                        Benefits = "• Flexible hybrid schedule\n• Comprehensive health insurance\n• Annual learning allowance",
                        RequiredSkills = "C#, ASP.NET Core, Entity Framework Core, SQL Server, JavaScript, Bootstrap",
                        PreferredSkills = "Azure, SignalR, Docker, Git",
                        MinExperienceYears = 1,
                        MaxExperienceYears = 4,
                        MinSalary = 650000,
                        MaxSalary = 1200000,
                        SalaryPeriod = SalaryPeriod.Annual,
                        City = "Bengaluru",
                        State = "Karnataka",
                        Country = "India",
                        ApplicationDeadlineUtc = DateTime.UtcNow.AddDays(45),
                        ContactEmail = "careers@novatech.example",
                        Status = JobStatus.Approved,
                        IsActive = true,
                        IsFeatured = true,
                        ApprovedAtUtc = DateTime.UtcNow.AddDays(-10),
                        ApprovedByAdminId = adminId,
                        CreatedAtUtc = DateTime.UtcNow.AddDays(-10)
                    },
                    new Job
                    {
                        RecruiterProfileId = recProfile1.Id,
                        CompanyProfileId = comp1.Id,
                        CategoryId = categories["Data Science"],
                        Title = "Junior Data Analyst",
                        NumberOfOpenings = 2,
                        EmploymentType = EmploymentType.FullTime,
                        WorkMode = WorkMode.Remote,
                        Description = "Transform product and recruitment telemetry into clear dashboards, SQL reports, and actionable insights for leadership teams.",
                        Responsibilities = "• Build SQL queries and automated monthly analytics reports.\n• Partner with stakeholders to define KPIs and track funnel metrics.\n• Maintain data hygiene and documentation.",
                        Qualifications = "• Degree in Data Science, Statistics, BCA, or equivalent.\n• Familiarity with SQL, Excel, and data visualization tools.",
                        Benefits = "• 100% Remote flexibility\n• Equipment stipend\n• Mentorship program",
                        RequiredSkills = "SQL, Excel, Power BI, Python, Data Visualization",
                        PreferredSkills = "Tableau, Statistics",
                        MinExperienceYears = 0,
                        MaxExperienceYears = 2,
                        MinSalary = 450000,
                        MaxSalary = 800000,
                        SalaryPeriod = SalaryPeriod.Annual,
                        City = "Bengaluru",
                        State = "Karnataka",
                        Country = "India",
                        ApplicationDeadlineUtc = DateTime.UtcNow.AddDays(38),
                        ContactEmail = "careers@novatech.example",
                        Status = JobStatus.Approved,
                        IsActive = true,
                        IsFeatured = true,
                        ApprovedAtUtc = DateTime.UtcNow.AddDays(-7),
                        ApprovedByAdminId = adminId,
                        CreatedAtUtc = DateTime.UtcNow.AddDays(-7)
                    },
                    new Job
                    {
                        RecruiterProfileId = recProfile1.Id,
                        CompanyProfileId = comp1.Id,
                        CategoryId = categories["Cyber Security"],
                        Title = "Information Security Analyst",
                        NumberOfOpenings = 1,
                        EmploymentType = EmploymentType.FullTime,
                        WorkMode = WorkMode.Onsite,
                        Description = "Monitor cloud and web infrastructure for threats, coordinate vulnerability assessments, and strengthen secure development practices.",
                        Responsibilities = "• Review SIEM alerts and conduct incident triage.\n• Assist with OWASP Top 10 application reviews.\n• Document remediation workflows with engineering teams.",
                        Qualifications = "• Degree in Cybersecurity, IT, or related discipline.\n• Foundational understanding of networking, web security, and Linux.",
                        Benefits = "• Certification sponsorship\n• Health and wellness benefits",
                        RequiredSkills = "OWASP, Network Security, SIEM, Linux, Incident Response",
                        PreferredSkills = "CEH, Azure Security",
                        MinExperienceYears = 1,
                        MaxExperienceYears = 3,
                        MinSalary = 700000,
                        MaxSalary = 1150000,
                        SalaryPeriod = SalaryPeriod.Annual,
                        City = "Hyderabad",
                        State = "Telangana",
                        Country = "India",
                        ApplicationDeadlineUtc = DateTime.UtcNow.AddDays(30),
                        ContactEmail = "careers@novatech.example",
                        Status = JobStatus.Approved,
                        IsActive = true,
                        IsFeatured = false,
                        ApprovedAtUtc = DateTime.UtcNow.AddDays(-5),
                        ApprovedByAdminId = adminId,
                        CreatedAtUtc = DateTime.UtcNow.AddDays(-5)
                    }
                );
            }

            var rec2Email = "talent@brightwave.example";
            var rec2 = new ApplicationUser
            {
                UserName = rec2Email,
                Email = rec2Email,
                FullName = "Rohan Kulkarni",
                MobileNumber = "9823456710",
                EmailConfirmed = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-12)
            };
            if ((await userManager.CreateAsync(rec2, "Recruiter@123")).Succeeded)
            {
                await userManager.AddToRoleAsync(rec2, Roles.Recruiter);
                var recProfile2 = new RecruiterProfile
                {
                    UserId = rec2.Id,
                    Designation = "People Operations Manager",
                    VerificationStatus = RecruiterVerificationStatus.Approved,
                    VerifiedAtUtc = DateTime.UtcNow.AddDays(-11),
                    VerifiedByAdminId = adminId,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-12)
                };
                context.RecruiterProfiles.Add(recProfile2);
                await context.SaveChangesAsync();

                var comp2 = new CompanyProfile
                {
                    RecruiterProfileId = recProfile2.Id,
                    CompanyName = "BrightWave Digital",
                    Website = "https://brightwave.example",
                    Industry = "Digital Marketing & FinTech",
                    CompanySize = "51-200 employees",
                    FoundedYear = 2019,
                    Address = "Hinjewadi Phase 2, Tech Avenue",
                    City = "Pune",
                    State = "Maharashtra",
                    Country = "India",
                    Description = "BrightWave Digital partners with high-growth startups across India to scale digital products, brand campaigns, and customer experiences.",
                    ContactEmail = "talent@brightwave.example",
                    ContactNumber = "020-6612-3400",
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-12)
                };
                context.CompanyProfiles.Add(comp2);
                await context.SaveChangesAsync();

                context.Jobs.AddRange(
                    new Job
                    {
                        RecruiterProfileId = recProfile2.Id,
                        CompanyProfileId = comp2.Id,
                        CategoryId = categories["Marketing"],
                        Title = "Digital Marketing Specialist",
                        NumberOfOpenings = 2,
                        EmploymentType = EmploymentType.FullTime,
                        WorkMode = WorkMode.Hybrid,
                        Description = "Own SEO, paid performance campaigns, and content calendars that drive qualified organic and paid growth.",
                        Responsibilities = "• Execute multi-channel campaigns across search and social.\n• Analyze conversion funnels and report ROI monthly.\n• Coordinate with designers on campaign landing pages.",
                        Qualifications = "• Bachelor's degree in Marketing, Business, or related field.\n• Hands-on experience with Google Analytics and SEO tools.",
                        Benefits = "• Performance bonuses\n• Hybrid work culture\n• Team offsites",
                        RequiredSkills = "SEO, Google Analytics, Content Marketing, Social Media, Paid Ads",
                        PreferredSkills = "Copywriting, HubSpot",
                        MinExperienceYears = 1,
                        MaxExperienceYears = 3,
                        MinSalary = 420000,
                        MaxSalary = 720000,
                        SalaryPeriod = SalaryPeriod.Annual,
                        City = "Pune",
                        State = "Maharashtra",
                        Country = "India",
                        ApplicationDeadlineUtc = DateTime.UtcNow.AddDays(40),
                        ContactEmail = "talent@brightwave.example",
                        Status = JobStatus.Approved,
                        IsActive = true,
                        IsFeatured = true,
                        ApprovedAtUtc = DateTime.UtcNow.AddDays(-4),
                        ApprovedByAdminId = adminId,
                        CreatedAtUtc = DateTime.UtcNow.AddDays(-4)
                    },
                    new Job
                    {
                        RecruiterProfileId = recProfile2.Id,
                        CompanyProfileId = comp2.Id,
                        CategoryId = categories["Human Resources"],
                        Title = "HR Recruitment Coordinator",
                        NumberOfOpenings = 1,
                        EmploymentType = EmploymentType.FullTime,
                        WorkMode = WorkMode.Onsite,
                        Description = "Coordinate candidate scheduling, screening calls, onboarding workflows, and employer branding initiatives.",
                        Responsibilities = "• Manage interview pipelines and coordinate panels.\n• Support candidate communication with warmth and speed.\n• Maintain accurate ATS records.",
                        Qualifications = "• Strong interpersonal and organizational skills.\n• Graduate in HR, BBA, or related stream.",
                        Benefits = "• Friendly people-first culture\n• Health insurance\n• Paid leave",
                        RequiredSkills = "Recruitment, Interview Scheduling, Communication, ATS, Onboarding",
                        PreferredSkills = "LinkedIn Recruiter, Excel",
                        MinExperienceYears = 0,
                        MaxExperienceYears = 2,
                        MinSalary = 320000,
                        MaxSalary = 500000,
                        SalaryPeriod = SalaryPeriod.Annual,
                        City = "Pune",
                        State = "Maharashtra",
                        Country = "India",
                        ApplicationDeadlineUtc = DateTime.UtcNow.AddDays(32),
                        ContactEmail = "talent@brightwave.example",
                        Status = JobStatus.Approved,
                        IsActive = true,
                        IsFeatured = true,
                        ApprovedAtUtc = DateTime.UtcNow.AddDays(-3),
                        ApprovedByAdminId = adminId,
                        CreatedAtUtc = DateTime.UtcNow.AddDays(-3)
                    },
                    new Job
                    {
                        RecruiterProfileId = recProfile2.Id,
                        CompanyProfileId = comp2.Id,
                        CategoryId = categories["Finance"],
                        Title = "Financial Analyst Associate",
                        NumberOfOpenings = 2,
                        EmploymentType = EmploymentType.FullTime,
                        WorkMode = WorkMode.Hybrid,
                        Description = "Support budgeting, variance forecasting, and executive financial modeling across business units.",
                        Responsibilities = "• Prepare monthly P&L variance analyses.\n• Build dynamic financial models in Excel.\n• Collaborate with accounting on quarterly close.",
                        Qualifications = "• B.Com, BBA Finance, MBA, or equivalent.\n• Strong analytical skills and attention to detail.",
                        Benefits = "• Hybrid flexibility\n• Annual bonus",
                        RequiredSkills = "Financial Modeling, Excel, Budgeting, Forecasting, Accounting",
                        PreferredSkills = "SQL, Power BI",
                        MinExperienceYears = 1,
                        MaxExperienceYears = 3,
                        MinSalary = 500000,
                        MaxSalary = 850000,
                        SalaryPeriod = SalaryPeriod.Annual,
                        City = "Mumbai",
                        State = "Maharashtra",
                        Country = "India",
                        ApplicationDeadlineUtc = DateTime.UtcNow.AddDays(28),
                        ContactEmail = "talent@brightwave.example",
                        Status = JobStatus.Approved,
                        IsActive = true,
                        IsFeatured = true,
                        ApprovedAtUtc = DateTime.UtcNow.AddDays(-2),
                        ApprovedByAdminId = adminId,
                        CreatedAtUtc = DateTime.UtcNow.AddDays(-2)
                    }
                );
            }

            await context.SaveChangesAsync();

            // Create one starter candidate account in Development
            var candEmail = "candidate@hireexpert.example";
            var cand = new ApplicationUser
            {
                UserName = candEmail,
                Email = candEmail,
                FullName = "Priya Patel",
                MobileNumber = "9898123456",
                EmailConfirmed = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow.AddDays(-6)
            };
            if ((await userManager.CreateAsync(cand, "Candidate@123")).Succeeded)
            {
                await userManager.AddToRoleAsync(cand, Roles.Candidate);
                var candProfile = new CandidateProfile
                {
                    UserId = cand.Id,
                    CurrentLocation = "Ahmedabad, Gujarat",
                    ProfessionalTitle = "Full-Stack .NET Developer",
                    CareerSummary = "Final-year BCA graduate passionate about ASP.NET Core MVC, SQL Server database architecture, and clean user experiences.",
                    TotalExperienceYears = 0.5m,
                    PreferredLocation = "Bengaluru / Pune / Remote",
                    ExpectedSalary = 550000,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-6)
                };
                context.CandidateProfiles.Add(candProfile);
                await context.SaveChangesAsync();

                context.CandidateSkills.AddRange(
                    new CandidateSkill { CandidateProfileId = candProfile.Id, SkillName = "C#", ProficiencyLevel = "Intermediate" },
                    new CandidateSkill { CandidateProfileId = candProfile.Id, SkillName = "ASP.NET Core", ProficiencyLevel = "Intermediate" },
                    new CandidateSkill { CandidateProfileId = candProfile.Id, SkillName = "SQL Server", ProficiencyLevel = "Intermediate" },
                    new CandidateSkill { CandidateProfileId = candProfile.Id, SkillName = "Bootstrap 5", ProficiencyLevel = "Advanced" }
                );
                context.CandidateEducations.Add(new CandidateEducation
                {
                    CandidateProfileId = candProfile.Id,
                    Degree = "Bachelor of Computer Applications (BCA)",
                    Institution = "Gujarat University",
                    Specialization = "Software Engineering",
                    PassingYear = 2026,
                    Score = "8.7 CGPA"
                });
                await context.SaveChangesAsync();
            }
        }
    }
}
