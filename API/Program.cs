using API.Abstractions;
using API.Implementations;
using API.Implementations.Repository;
using Ardalis.Result;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddMemoryCache();

var corsPolicy = builder.Configuration.GetSection("CorsFrontEnd");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"),
            npgsqlOptions =>
            {
                npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null)
                    .MaxBatchSize(20);
            })
        .LogTo(Console.WriteLine, LogLevel.Information)
        .EnableDetailedErrors(builder.Environment.IsDevelopment())
        .EnableSensitiveDataLogging(builder.Environment.IsDevelopment())
        .EnableServiceProviderCaching(false));

builder.Services.AddScoped<IStudentDomain, StudentDomain>();
builder.Services.AddScoped<IQuestionsDomain, QuestionsDomain>();
builder.Services.AddScoped<ICatalogsDomain, CatalogsDomain>();
builder.Services.AddScoped<IInstitutionDomain, InstitutionDomain>();
builder.Services.AddScoped<ICareerDomain, CareerDomain>();
builder.Services.AddScoped<IRecommendationDomain, RecommendationDomain>();
builder.Services.AddTransient<IUploadDataDomain, UploadDataDomain>();

builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IInstitutionRepository, InstitutionRepository>();
builder.Services.AddScoped<ICareerInstitutionRepository, CareerInstitutionRepository>();
builder.Services.AddScoped<ICareerCampusRepository, CareerCampusRepository>();

// --- Auth: validate bearer JWTs issued by Supabase Auth (asymmetric keys, fetched via JWKS) ---
// Config: Auth:Authority (https://<ref>.supabase.co/auth/v1), Auth:Audience (default "authenticated"),
//         Auth:AllowedClientIds (optional; checked against the token's client_id claim),
//         Auth:Enabled (false = endpoints stay public while rolling out).
var authSection = builder.Configuration.GetSection("Auth");
var authEnabled = authSection.GetValue<bool>("Enabled");
var allowedClientIds = authSection.GetSection("AllowedClientIds").Get<string[]>() ?? [];

var authority = authSection["Authority"];
if (!string.IsNullOrWhiteSpace(authority))
{
    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.Authority = authority;
            options.Audience = authSection["Audience"] ?? "authenticated";
            options.MapInboundClaims = false;
        });
}
else if (authEnabled)
{
    throw new InvalidOperationException("Auth:Enabled is true but Auth:Authority is not configured.");
}
else
{
    builder.Services.AddAuthentication();
}

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ApiClient", policy =>
    {
        policy.RequireAuthenticatedUser();
        if (allowedClientIds.Length > 0)
            policy.RequireClaim("client_id", allowedClientIds);
    });

    // When enabled, every endpoint requires a valid token unless marked [AllowAnonymous].
    if (authEnabled)
        options.FallbackPolicy = options.GetPolicy("ApiClient");
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(corsPolicy.Value)
            .AllowAnyMethod()
            .AllowAnyHeader();
    });
});

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = actionContext =>
    {
        var errors = actionContext.ModelState
            .Where(e => e.Value?.Errors.Count > 0)
            .Select(e => new ValidationError()
            {
                Identifier = e.Key,
                ErrorMessage = string.Join(",", e.Value?.Errors.Select(x => x.ErrorMessage) ?? [])
            });

        return new BadRequestObjectResult(errors);
    };
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Cloud Run terminates TLS; only redirect locally.
if (app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

app.UseCors("AllowFrontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapControllers();

await app.RunAsync();