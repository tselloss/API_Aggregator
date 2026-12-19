using System.Text.Json.Nodes;
using ApiAggregator.Api.Contracts;
using ApiAggregator.Core.Abstractions;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace ApiAggregator.Api.OpenApi;

/// <summary>
/// Fills in the allowed values of "sources" and "category" from the registered sources, so
/// Swagger shows them as lists. A new API shows up there without touching this class.
/// </summary>
internal sealed class AggregateParametersTransformer(IServiceScopeFactory scopes) : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var bindsAggregateRequest = context.Description.ParameterDescriptions
            .Any(parameter => parameter.ModelMetadata?.ContainerType == typeof(AggregateRequest));

        if (!bindsAggregateRequest || operation.Parameters is null)
        {
            return Task.CompletedTask;
        }

        // the aggregation service is scoped (its sources hold typed HttpClients)
        using var scope = scopes.CreateScope();
        var aggregation = scope.ServiceProvider.GetRequiredService<IAggregationService>();

        foreach (var parameter in operation.Parameters)
        {
            switch (parameter.Name)
            {
                case "sources" when parameter.Schema?.Items is OpenApiSchema items:
                    items.Enum = ToNodes(aggregation.SourceNames);
                    break;

                case "category" when parameter.Schema is OpenApiSchema schema:
                    schema.Enum = ToNodes(aggregation.Categories);
                    break;
            }
        }

        return Task.CompletedTask;
    }

    private static List<JsonNode> ToNodes(IEnumerable<string> values) => values.Select(value => (JsonNode)value).ToList();
}
