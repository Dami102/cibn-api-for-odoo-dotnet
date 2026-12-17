using System.Globalization;
using System.Reflection;
using System.Text;
using Cibn.Api.Data;
using Cibn.Api.Exceptions;
using Cibn.Api.Filters;
using Cibn.Api.Infrastructure.Ftp;
using Cibn.Api.Infrastructure.Json;
using Cibn.Api.Infrastructure.Mail;
using Cibn.Api.Middleware;
using Cibn.Api.Security;
using Cibn.Api.Services;
using Cibn.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

namespace Cibn.Api.Configuration;

public static class ServiceCollectionExtensions
{
    public const string BearerScheme = "bearerAuth";
    public const string ApiKeyScheme = "apiKeyAuth";

    /// <summary>Registers everything the API needs. Settings come from the same environment variables as the Node version.</summary>
    public static IServiceCollection AddCibnApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddCibnOptions();
        services.AddCibnDatabases(configuration);
        services.AddCibnServices();
        services.AddCibnAuthentication();
        services.AddCibnCors();
        services.AddCibnSwagger();

        services
            .AddControllers()
            .AddJsonOptions(options => CibnJson.ConfigureApi(options.JsonSerializerOptions))
            // Request bodies and query strings are validated by the services (as before), not by automatic 400 responses.
            .ConfigureApiBehaviorOptions(options => options.SuppressModelStateInvalidFilter = true);

        return services;
    }

    private static void AddCibnOptions(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>().Configure<IConfiguration>((options, config) =>
        {
            options.Secret = config["JWT_SECRET"] ?? string.Empty;
            options.RefreshSecret = config["REFRESH_TOKEN_SECRET"] ?? string.Empty;
        });

        services.AddOptions<FtpOptions>().Configure<IConfiguration>((options, config) =>
        {
            options.Host = config["FTP_HOST"] ?? string.Empty;
            options.User = config["FTP_USER"] ?? string.Empty;
            options.Password = config["FTP_PASSWORD"] ?? string.Empty;
            options.Port = int.TryParse(config["FTP_PORT"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) ? port : 21;
        });

        services.AddOptions<MailOptions>().Configure<IConfiguration>((options, config) =>
        {
            options.Host = config["MAIL_HOST"] ?? string.Empty;
            options.Port = int.TryParse(config["MAIL_PORT"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) ? port : 0;
            options.User = config["MAIL_USER"] ?? string.Empty;
            options.Password = config["MAIL_PASS"] ?? string.Empty;
            options.From = config["MAIL_FROM"] ?? string.Empty;
            options.To = config["MAIL_TO"] ?? string.Empty;
        });

        services.AddOptions<BillerOptions>().Configure<IConfiguration>((options, config) =>
            options.Name = config["BILLER_NAME"]);

        services.AddOptions<OdooApiKeyOptions>().Configure<IConfiguration>((options, config) =>
            options.Sha256Hashes = config["ODOO_API_KEY_SHA256"] ?? string.Empty);

        services.AddOptions<KeyStoreOptions>().Configure<IConfiguration>((options, config) =>
        {
            var path = config["Keys:FilePath"];
            if (!string.IsNullOrWhiteSpace(path))
            {
                options.FilePath = path;
            }
        });
    }

    private static void AddCibnDatabases(this IServiceCollection services, IConfiguration configuration)
    {
        // Two SQL Server databases: the main one (DB_*) and the journal one (JOURNAL_DB_*).
        services.AddDbContext<CibnDbContext>(options =>
            options.UseSqlServer(BuildConnectionString(configuration, "DB", "Cibn")));

        services.AddDbContext<JournalDbContext>(options =>
            options.UseSqlServer(BuildConnectionString(configuration, "JOURNAL_DB", "Journal")));

        services.AddHostedService<DatabaseConnectionCheck>();
    }

    /// <summary>
    /// Builds a connection string from <c>{prefix}_HOST/PORT/USER/PASSWORD/NAME</c> with the same TLS settings the
    /// Node version used (encrypted, server certificate trusted). A full <c>ConnectionStrings:{name}</c> value wins if set.
    /// </summary>
    internal static string BuildConnectionString(IConfiguration configuration, string prefix, string name)
    {
        var explicitConnectionString = configuration.GetConnectionString(name);
        if (!string.IsNullOrWhiteSpace(explicitConnectionString))
        {
            return explicitConnectionString;
        }

        var host = configuration[$"{prefix}_HOST"] ?? string.Empty;
        var port = configuration[$"{prefix}_PORT"];

        return new SqlConnectionStringBuilder
        {
            DataSource = string.IsNullOrWhiteSpace(port) ? host : $"{host},{port}",
            InitialCatalog = configuration[$"{prefix}_NAME"] ?? string.Empty,
            UserID = configuration[$"{prefix}_USER"] ?? string.Empty,
            Password = configuration[$"{prefix}_PASSWORD"] ?? string.Empty,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = true,
        }.ConnectionString;
    }

    private static void AddCibnServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IRemoteFileService, FtpFileService>();
        services.AddSingleton<IKeyService, KeyService>();
        services.AddSingleton<IEmailService, EmailService>();
        services.AddSingleton<ITokenService, TokenService>();

        services.AddScoped<SignatureValidationFilter>();

        services.AddScoped<ICibnAuthService, CibnAuthService>();
        services.AddScoped<ICibnMemberService, CibnMemberService>();
        services.AddScoped<ICibnJournalService, CibnJournalService>();
        services.AddScoped<ICibnPaymentService, CibnPaymentService>();
        services.AddScoped<ICibnOutstandingService, CibnOutstandingService>();
        services.AddScoped<ICibnPaymentCategoryService, CibnPaymentCategoryService>();
        services.AddScoped<ICibnAccountCodeService, CibnAccountCodeService>();
        services.AddScoped<IMembersOdooViewService, MembersOdooViewService>();
    }

    private static void AddCibnAuthentication(this IServiceCollection services)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer()
            .AddScheme<AuthenticationSchemeOptions, OdooApiKeyHandler>(ReadAccess.ApiKeyScheme, null)
            // A request that sends a key is judged on the key alone; a bad key never falls back to the member token.
            .AddPolicyScheme(ReadAccess.SelectorScheme, null, options =>
                options.ForwardDefaultSelector = context =>
                    context.Request.Headers.ContainsKey(OdooApiKeyHandler.HeaderName)
                        ? ReadAccess.ApiKeyScheme
                        : JwtBearerDefaults.AuthenticationScheme);

        services.AddAuthorization(options => options.AddPolicy(ReadAccess.Policy, policy => policy
            .AddAuthenticationSchemes(ReadAccess.SelectorScheme)
            .RequireAuthenticatedUser()
            // Keeps the key read-only even if this policy ends up on a write endpoint by mistake.
            .RequireAssertion(context =>
                context.User.Identity?.AuthenticationType != ReadAccess.ApiKeyScheme
                || (context.Resource is HttpContext http
                    && (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method))))));

        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.RequireHttpsMetadata = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = true,
                    RequireExpirationTime = false,
                    ClockSkew = TimeSpan.Zero,
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms =
                    [
                        SecurityAlgorithms.HmacSha256,
                        SecurityAlgorithms.HmacSha384,
                        SecurityAlgorithms.HmacSha512,
                    ],

                    // Resolved on each validation so a missing JWT_SECRET means "no token is valid" rather than a crash.
                    IssuerSigningKeyResolver = (_, _, _, _) =>
                        string.IsNullOrEmpty(jwt.Value.Secret)
                            ? []
                            : [new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Value.Secret))],
                };

                bearer.Events = new JwtBearerEvents
                {
                    // The original read the token as the second space-separated part of the Authorization header
                    // (whatever the scheme was called).
                    OnMessageReceived = context =>
                    {
                        var parts = context.Request.Headers.Authorization.ToString().Split(' ');
                        if (parts.Length > 1 && !string.IsNullOrEmpty(parts[1]))
                        {
                            context.Token = parts[1];
                        }

                        return Task.CompletedTask;
                    },

                    OnChallenge = async context =>
                    {
                        context.HandleResponse();

                        var message = context.AuthenticateFailure is null
                            ? "Unauthorised User"
                            : TokenService.DescribeFailure(context.AuthenticateFailure);

                        await ErrorResponseWriter.WriteAsync(context.HttpContext, new HttpException(message, 401));
                    },
                };
            });
    }

    private static void AddCibnCors(this IServiceCollection services)
    {
        services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .AllowAnyOrigin()
            .WithHeaders("Content-Type", "authorization", "signature", "signature_meth", "hash")
            .WithExposedHeaders("X-Total-Count")
            .WithMethods("GET", "HEAD", "PUT", "PATCH", "POST", "DELETE")));
    }

    private static void AddCibnSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "CIBN API Documentation For Member, Journal and Payment Management",
                Version = "1.0.0",
                Description = "API documentation for CIBN Member, Journal and Payment Management",
                License = new OpenApiLicense { Name = "ISC" },
            });

            var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
            var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            if (File.Exists(xmlPath))
            {
                options.IncludeXmlComments(xmlPath);
            }

            options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
            });

            options.AddSecurityDefinition(ApiKeyScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = OdooApiKeyHandler.HeaderName,
                Description = "Read-only key for Odoo",
            });
            options.OperationFilter<ReadAccessOperationFilter>();

            // Like the original, bearer auth is declared globally for the whole document.
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, document)] = [],
            });
        });
    }
}
