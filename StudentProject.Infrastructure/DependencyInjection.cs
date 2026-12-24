using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentProject.Application.Common.Interfaces;
using StudentProject.Domain.Interfaces;
using StudentProject.Infrastructure.Persistence;
using StudentProject.Infrastructure.Security;
using StudentProject.Infrastructure.YouTube;

namespace StudentProject.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Data Source=studentdb.db";

        services.AddDbContext<StudentProjectDbContext>(options =>
        {
            if (connectionString.Contains("Host=", StringComparison.OrdinalIgnoreCase) ||
                connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase))
            {
                options.UseNpgsql(connectionString);
            }
            else
            {
                options.UseSqlite(connectionString);
            }
        });

        services.AddScoped<IGradeRepository, GradeRepository>();
        services.AddScoped<ITeacherRepository, TeacherRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<IVideoRepository, VideoRepository>();
        services.AddScoped<IAdminUserRepository, AdminUserRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IYouTubeChannelRepository, YouTubeChannelRepository>();
        services.AddScoped<IVideoUploadRepository, VideoUploadRepository>();
        services.AddScoped<IYouTubeOAuthStateRepository, YouTubeOAuthStateRepository>();

        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<DbInitializer>();

        services.AddSingleton<IPasswordHasher>(_ => new PasswordHasher(
            configuration.GetValue("Security:PasswordHashIterations", PasswordHasher.DefaultIterations)));
        services.AddSingleton<ISecretProtector, SecretProtector>();
        services.AddSingleton(TimeProvider.System);

        services.AddHttpClient<IYouTubeService, YouTubeService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(60);
        });

        return services;
    }
}
