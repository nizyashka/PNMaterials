using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PNMaterialsAPI.ErrorHandling;
using PNMaterialsAPI.Identity;
using PNMaterialsAPI.Middleware;
using PNMaterialsInfrastructure;
using PNMaterialsInfrastructure.Identity;
using PNMaterialsInfrastructure.Services;
using Serilog;
using System.Text;

Log.Logger = new LoggerConfiguration()
            .WriteTo.Console()
            .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Add services to the container.

    builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

    builder.Services.AddIdentityCore<PNUser>(options =>
    {
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequiredLength = 6;
        options.Password.RequiredUniqueChars = 0;
    })
        .AddSignInManager()
        .AddUserManager<AspNetUserManager<PNUser>>()
        .AddRoles<IdentityRole<int>>()
        .AddDefaultTokenProviders()
        .AddEntityFrameworkStores<AppDbContext>();

    builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));

    builder.Services.AddSingleton<TokenService>();

    builder.Services.AddScoped<IdentitySeeder>();
    builder.Services.AddScoped<IMaterialCodeGenerator, MaterialCodeGenerator>();
    builder.Services.AddScoped<IRequestNumberGenerator, RequestNumberGenerator>();
    builder.Services.AddSerilog((services, lc) => lc
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
    );

    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options => 
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = builder.Configuration.GetSection("Jwt:Issuer").Value,
                ValidateAudience = true,
                ValidAudience = builder.Configuration.GetSection("Jwt:Audience").Value,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration.GetSection("Jwt:SecretKey").Value!)),
                ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            };
        });
    builder.Services.AddControllers();
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
    builder.Services.AddOpenApi();

    var app = builder.Build();

    var connection = new SqlConnectionStringBuilder(builder.Configuration.GetConnectionString("DefaultConnection"));

    app.Logger.LogInformation(
        "Сервер запускается. Версия {Version}, окружение {Environment}, база данных {Database} на {DataSource}",
        typeof(Program).Assembly.GetName().Version?.ToString(),
        app.Environment.EnvironmentName,
        connection.InitialCatalog,
        connection.DataSource);

    app.UseSerilogRequestLogging();

    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
    }

    app.UseExceptionHandler();

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "PN-Materials API"));
    }

    app.UseHttpsRedirection();

    app.UseAuthentication();
    app.UseMiddleware<UserBlockMiddleware>();
    app.UseAuthorization();

    app.MapControllers();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Неожиданная ошибка во время запуска приложения");
    return 1;
}
finally
{
    Log.CloseAndFlush();
}

return 0;