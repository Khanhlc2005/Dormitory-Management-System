using Dorm.Infrastructure.Common;
using Microsoft.OpenApi;

namespace Dorm.Api.Common;

public static class SharedKitExtensions
{
    public static IServiceCollection AddDormSharedKit(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserAccessor, HttpCurrentUserAccessor>();

        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo { Title = "Dorm API", Version = "v1" });
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Đăng nhập qua /api/auth/login rồi dán JWT token vào đây.",
            });
            c.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", doc)] = [],
            });
        });

        services.AddCors(o => o.AddDefaultPolicy(p =>
        {
            var origins = configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
            p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
        }));

        return services;
    }

    public static WebApplication UseDormSharedKit(this WebApplication app)
    {
        app.UseExceptionHandler();
        return app;
    }
}
