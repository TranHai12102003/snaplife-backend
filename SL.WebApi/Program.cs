using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SL.Domain.Common.Constants;
using SL.Domain.Common.Ultilities;
using SL.Domain.Configurations;
using SL.Domain.Interfaces.Services;
using SL.Infrastructures;
using SL.Infrastructures.EntityFramework.SeedData;
using SL.Infrastructures.Identity;
using SL.Services;
using SL.WebApi.Hubs;
using SL.WebApi.Middleware;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// Config appsettings (appsettings.Local.json & User Secrets are git-ignored for local credentials)
builder.Configuration
    .SetBasePath(builder.Environment.ContentRootPath)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
    .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>(optional: true);
}

builder.Configuration.AddEnvironmentVariables();

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new DateOnlyJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
    });

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(setup =>
{
    setup.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SnapLife - APIs",
        Version = "v1"
    });
    setup.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme()
    {
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Sample for login: 'Bearer + {your_token}'"
    });
    setup.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
    setup.MapType<DateOnly>(() => new OpenApiSchema
    {
        Type = "string",
        Format = "date"
    });
});

// Forwarded headers for cloud TLS reverse proxies (e.g., Render)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// CORS (supports Web & Mobile SignalR WebSocket/LongPolling + credentials)
builder.Services.AddCors(options =>
{
    options.AddPolicy(name: Strings.AllowOrigins.PolicyWithOrigins, policy =>
    {
        policy.SetIsOriginAllowed(_ => true)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// JWT Authentication (unified JwtSettings + SignalR query token extraction)
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
builder.Services.AddAuthentication(opt =>
{
    opt.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    opt.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(opt =>
{
    opt.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key))
    };

    opt.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/chat"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        },
        OnTokenValidated = async context =>
        {
            if (context.Principal == null)
            {
                context.Fail("Invalid token principal.");
                return;
            }

            var resolver = context.HttpContext.RequestServices
                .GetRequiredService<IBinaryPermissionRuntimeResolver>();
            var securityState = await resolver.ValidateTokenSecurityStateAsync(
                context.Principal,
                context.HttpContext.RequestAborted);

            if (!securityState.IsValid)
            {
                context.Fail(securityState.Message ?? "Token has been revoked or account is inactive.");
            }
        }
    };
});

// Onion Architecture Composition Root
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddMemoryCache();

// Real-time Chat SignalR Hub (Phase C-3)
builder.Services.AddSignalR(options =>
{
    // Match frontend 60s timeout to prevent false disconnects over tunnels & throttled background tabs
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
})
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.PropertyNamingPolicy = null;
        options.PayloadSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
    });
builder.Services.AddSingleton<IChatPresenceTracker, InMemoryChatPresenceTracker>();
builder.Services.AddScoped<IChatRealtimeNotifier, SignalRChatRealtimeNotifier>();
builder.Services.AddScoped<IReactionRealtimeNotifier, SignalRReactionRealtimeNotifier>();

var app = builder.Build();

var activeStorageProvider = builder.Configuration
    .GetSection(CloudinarySettings.SectionName)
    .Get<CloudinarySettings>()?.IsConfigured == true
    ? "Cloudinary"
    : "Local";
app.Logger.LogInformation("Active file storage provider: {StorageProvider}", activeStorageProvider);

var autoSeedRoles = builder.Configuration.GetValue("Database:AutoSeedRoles", true);
if (autoSeedRoles)
{
    try
    {
        await using var scope = app.Services.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<AspNetRoles>>();
        await PermissionRoleSeeder.SeedAsync(roleManager);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Failed to seed default roles/permissions on startup. Verify ConnectionStrings:SnapLifeDatabase.");
    }
}

app.UseForwardedHeaders();
app.UseMiddleware<ErrorHandlerMiddleware>();

var enableSwagger = app.Environment.IsDevelopment() || builder.Configuration.GetValue("Swagger:Enabled", false);
if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    utc = DateTime.UtcNow
}));

app.MapGet("/", () => Results.Content(
    "<h1>Welcome to SnapLife WebAPI!</h1><h4><a href='/swagger/index.html'>Swagger UI</a> | <a href='/health'>Health Check</a></h4>",
    "text/html"));

if (builder.Configuration.GetValue("EnableHttpsRedirection", false))
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseCors(Strings.AllowOrigins.PolicyWithOrigins);
app.UseAuthentication();
app.UseAuthorization();
app.UseSession();

app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
