using Cibn.Api.Configuration;
using Cibn.Api.Middleware;

// Same behaviour as `dotenv.config()` in the Node version: a .env file fills in anything not already set.
DotEnvLoader.LoadIfPresent();

var builder = WebApplication.CreateBuilder(args);

ConfigureListeningPort(builder);
builder.Services.AddCibnApi(builder.Configuration);

var app = builder.Build();

// First, so the rate limits and logs see the caller's IP rather than Azure's front end.
app.UseForwardedHeaders();
app.UseCors();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseRateLimiter();
app.UseMiddleware<ApiKeyWriteGuardMiddleware>();

// Swagger UI lives at /api-docs, like the original.
app.UseSwagger(options => options.RouteTemplate = "api-docs/{documentName}/swagger.json");
app.UseSwaggerUI(options =>
{
    options.RoutePrefix = "api-docs";
    options.SwaggerEndpoint("/api-docs/v1/swagger.json", "CIBN API v1");
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// The original read the port from the PORT environment variable (the README documents http://localhost:3000).
static void ConfigureListeningPort(WebApplicationBuilder builder)
{
    var port = builder.Configuration["PORT"];
    if (!string.IsNullOrWhiteSpace(port))
    {
        builder.WebHost.UseUrls($"http://*:{port}");
    }
    else if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]))
    {
        builder.WebHost.UseUrls("http://localhost:3000");
    }
}

// Lets the integration tests host the app in-process.
public partial class Program;
