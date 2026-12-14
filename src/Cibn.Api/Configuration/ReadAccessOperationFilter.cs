using Cibn.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Cibn.Api.Configuration;

/// <summary>Documents the API key as an alternative to the member token on the endpoints that accept it.</summary>
public sealed class ReadAccessOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var acceptsApiKey = context.ApiDescription.ActionDescriptor.EndpointMetadata
            .OfType<IAuthorizeData>()
            .Any(data => data.Policy == ReadAccess.Policy);

        if (!acceptsApiKey)
        {
            return;
        }

        operation.Security =
        [
            RequirementFor(ServiceCollectionExtensions.BearerScheme, context.Document),
            RequirementFor(ServiceCollectionExtensions.ApiKeyScheme, context.Document),
        ];
    }

    private static OpenApiSecurityRequirement RequirementFor(string scheme, OpenApiDocument document) =>
        new() { [new OpenApiSecuritySchemeReference(scheme, document)] = [] };
}
