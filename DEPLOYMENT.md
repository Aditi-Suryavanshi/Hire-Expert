# HireExpert – Production Deployment Guide

## 1. Prerequisites
- .NET 9.0 Hosting Bundle / Runtime (on Windows Server + IIS or Linux + Nginx/Kestrel)
- Microsoft SQL Server (2019/2022/2025 Express, Standard, or Azure SQL)
- Valid SSL/TLS certificate for HTTPS
- SMTP credentials for password reset & email verification emails

## 2. Production Configuration
Do **not** commit production credentials or local SQL Server details into source control. Configure them using environment variables or a secure secret vault:

```powershell
# Database Connection
$env:ConnectionStrings__DefaultConnection = "Server=YOUR_PROD_SERVER;Database=HireExpertDB;User Id=hireexpert_app;Password=STRONG_PASSWORD;TrustServerCertificate=False;MultipleActiveResultSets=True;"

# Initial Admin Seed (only used when no Admin user exists yet)
$env:HIREEXPERT_ADMIN_EMAIL = "admin@yourdomain.com"
$env:HIREEXPERT_ADMIN_PASSWORD = "YOUR_STRONG_UNIQUE_PASSWORD"

# SMTP Email Configuration
$env:EmailSettings__SmtpHost = "smtp.yourdomain.com"
$env:EmailSettings__SmtpPort = "587"
$env:EmailSettings__EnableSsl = "true"
$env:EmailSettings__SenderEmail = "noreply@yourdomain.com"
$env:EmailSettings__SenderName = "HireExpert Recruitment"
$env:EmailSettings__Username = "smtp-user"
$env:EmailSettings__Password = "smtp-password"

# ASP.NET Core Environment
$env:ASPNETCORE_ENVIRONMENT = "Production"
```

## 3. Publishing the Application
```bash
dotnet publish HireExpertDB/HireExpertDB.csproj -c Release -o ./publish
```

## 4. Database Setup & Backups
1. Provision `HireExpertDB` on your production SQL Server with a dedicated least-privilege SQL login (`db_datareader`, `db_datawriter`, `db_ddladmin` during migration).
2. Apply EF Core migrations:
   ```bash
   dotnet ef database update --project HireExpertDB/HireExpertDB.csproj
   ```
   *(The app also runs `context.Database.MigrateAsync()` safely on startup.)*
3. Schedule automated daily **FULL** backups and hourly transaction log backups in SQL Server Agent or your managed cloud database portal. Store backups off-server and periodically test restores.

## 5. Secure Resume Storage
By default, candidate resumes are stored outside `wwwroot` at `App_Data/Resumes`. For production:
- Point `FileStorage:ResumeStoragePath` to a persistent, non-public directory or encrypted cloud object storage with restricted OS permissions so only the app pool identity can read/write.
- Ensure `wwwroot/uploads` is backed up alongside the database.

## 6. HTTPS & Security Hardening
- Enable HSTS and HTTPS redirection (already configured in `Program.cs`).
- Authentication cookies automatically enforce `SecurePolicy = Always` in Production and `HttpOnly = true`.
- Configure structured logging (e.g., Serilog / Application Insights) and reverse proxy forwarded headers if hosting behind Nginx/IIS ARR.
