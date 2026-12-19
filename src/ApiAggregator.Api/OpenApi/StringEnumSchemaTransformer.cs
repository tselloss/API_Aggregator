using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace ApiAggregator.Api.OpenApi;

/// <summary>
/// Enum schemas only list their values, so Swagger showed sortBy and order as "any".
/// This adds type: string.
/// </summary>
internal sealed class StringEnumSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.JsonTypeInfo.Type.IsEnum)
        {
            schema.Type = JsonSchemaType.String;
        }

        return Task.CompletedTask;
    }
}
