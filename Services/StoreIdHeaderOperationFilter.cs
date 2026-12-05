using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ShopAPI.Services;

public sealed class StoreIdHeaderOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var path = context.ApiDescription.RelativePath;
        if (string.Equals(
                path,
                "api/super-admin/auth/register",
                StringComparison.OrdinalIgnoreCase))
        {
            operation.Parameters ??= new List<OpenApiParameter>();
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "X-Platform-Admin-Bootstrap-Key",
                In = ParameterLocation.Header,
                Required = true,
                Description = "One-time bootstrap secret configured on the server.",
                Schema = new OpenApiSchema { Type = "string" }
            });
            return;
        }

        if (string.IsNullOrWhiteSpace(path) ||
            !path.StartsWith("api/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("api/auth/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("api/super-admin/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("api/stores/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("api/customers/me/profile", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        operation.Parameters ??= new List<OpenApiParameter>();
        if (operation.Parameters.Any(parameter =>
                parameter.Name.Equals("X-Store-Id", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        operation.Parameters.Add(new OpenApiParameter
        {
            Name = "X-Store-Id",
            In = ParameterLocation.Header,
            Required = true,
            Description = "Selected approved shop ID from your accessible shops.",
            Schema = new OpenApiSchema { Type = "integer", Format = "int32" }
        });
    }
}
