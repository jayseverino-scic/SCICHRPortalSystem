//var builder = WebApplication.CreateBuilder(args);

//// Add services to the container.

//builder.Services.AddControllers();
//// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
//builder.Services.AddOpenApi();

//var app = builder.Build();

//// Configure the HTTP request pipeline.
//if (app.Environment.IsDevelopment())
//{
//    app.MapOpenApi();
//}

//app.UseHttpsRedirection();

//app.UseAuthorization();

//app.MapControllers();

//app.Run();
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using SCICHRPortal.API.BackgroundJobs;
using SCICHRPortal.API.Extensions;
using SCICHRPortal.Repository;
using SCICHRPortal.Service.Interfaces;
using SCICHRPortal.Utility.Cryptography;
using SCICHRPortal.Utility.Cryptography.Interfaces;
using SCICHRPortal.Utility.HttpContext.Implementations;
using SCICHRPortal.Utility.HttpContext.Interfaces;
using SCICHRPortal.Utility.Settings;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
{
    var sources = builder.Configuration.Sources;
    var developmentSettings = sources.OfType<JsonConfigurationSource>()
        .Last(source => source.Path == "appsettings.Development.json");
    sources.Insert(sources.IndexOf(developmentSettings) + 1, new JsonConfigurationSource
    {
        Path = "appsettings.Local.json",
        FileProvider = builder.Environment.ContentRootFileProvider,
        Optional = true
    });
}

OfficeOpenXml.ExcelPackage.License.SetNonCommercialPersonal("Manuel A. Rivas Jr.");
// Add services to the container.
builder.Services.AddDerivedClassesServices();
builder.Services.AddScoped<SCICHRPortal.Utility.Securities.ProjectDataScope>();
builder.Services.AddHttpClient();
builder.Services.AddJiraRequests(builder.Configuration);
builder.Services.AddScoped<IUserCredentialDelivery, SCICHRPortal.API.Storage.UserCredentialDelivery>();
builder.Services.AddAttendanceImports(builder.Configuration);
builder.Services.AddSingleton<ITimeLogAttachmentStorage>(_ =>
    new SCICHRPortal.API.Storage.LocalTimeLogAttachmentStorage(Path.GetFullPath(
        builder.Configuration["TimeLogAttachments:LocalPath"] ?? "App_Data/TimeLogAttachments",
        builder.Environment.ContentRootPath)));

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    options.JsonSerializerOptions.WriteIndented = true;
});
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var tokenKey = builder.Configuration.GetValue<string>("JWTSecretKey");
var key = Encoding.ASCII.GetBytes(tokenKey);


builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = false,
        ValidateAudience = false
    };
});

var appSettingsSection = builder.Configuration.GetSection("AppSettings");
builder.Services.Configure<AppSettings>(appSettingsSection);

builder.Services.AddPortalEmail(builder.Configuration);


builder.Services.AddSingleton<IRefreshTokenGenerator, RefreshTokenGenerator>();
builder.Services.AddSingleton<IJsonWebTokenGenerator>(sp => new JsonWebTokenGenerator(tokenKey, sp.GetService<IRefreshTokenGenerator>()!));

builder.Services.AddScoped<IHttpContextService, HttpContextService>();

builder.Services.TryAddSingleton<IHttpContextAccessor, HttpContextAccessor>();


//builder.Services.AddDbContext<ApplicationContext>(options =>
//               options.UseSqlServer(
//                   builder.Configuration.GetConnectionString("DefaultConnection"),
//                   options => options.MigrationsAssembly("WebEnrolmentSystem.Repository")));

string mySqlConnectionStr = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationContext>(options =>
    options.UseNpgsql(mySqlConnectionStr,
    //ServerVersion.AutoDetect(mySqlConnectionStr),
     options => options.MigrationsAssembly("SCICHRPortal.Repository")));

builder.Services.AddDbContext<ClaraFormsContext>(options =>
{
    var connection = new NpgsqlConnectionStringBuilder(builder.Configuration.GetConnectionString("ClaraFormsConnection"));
    if (!string.IsNullOrWhiteSpace(connection.RootCertificate) && !Path.IsPathFullyQualified(connection.RootCertificate))
    {
        connection.RootCertificate = Path.GetFullPath(connection.RootCertificate, AppContext.BaseDirectory);
    }

    options.UseNpgsql(connection.ConnectionString);
});

//builder.Services.AddDbContext<TimekeepingContext>(options =>
//    options.UseSqlServer(builder.Configuration.GetConnectionString("TimekeepingConnection")));

builder.Services.AddDbContext<TimekeepingContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("TimekeepingConnection"), sqlOptions => sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(30),
            errorNumbersToAdd: null)));

//builder.Services.AddDbContext<XscribeContext>(options =>
//    options.UseMySQL(builder.Configuration.GetConnectionString("XscribeConnection"), sqlOptions => sqlOptions.EnableRetryOnFailure(
//            maxRetryCount: 5,
//            maxRetryDelay: TimeSpan.FromSeconds(30),
//            errorNumbersToAdd: null)));

string mySql2ConnectionStr = builder.Configuration.GetConnectionString("XscribeConnection");
builder.Services.AddDbContext<XscribeContext>(options =>
    options.UseMySQL(mySql2ConnectionStr,
     //ServerVersion.AutoDetect(mySqlConnectionStr),
     options => options.MigrationsAssembly("SCICHRPortal.Repository")));

builder.Services.AddCors(options =>
           options.AddDefaultPolicy(
               b =>
               {
                   //builder.WithOrigins(Configuration["WebBaseUrl"])
                   // .AllowAnyHeader()
                   // .AllowAnyMethod();

                   b.AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders("Attendance-Requests-Pending");
               }
           ));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseMiddleware<SCICHRPortal.API.Authorization.ProjectDataScopeMiddleware>();
app.UseAuthorization();
app.UseAttendanceDashboard();
app.UseEndpoints(endpoints =>
{
    endpoints.MapControllers();
});

app.RegisterAttendanceImports();
app.Run();

