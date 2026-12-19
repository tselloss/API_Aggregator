using System.Text.Json;
using System.Text.Json.Serialization;
using ApiAggregator.Api.Auth;
using ApiAggregator.Api.Errors;
using ApiAggregator.Api.OpenApi;
using ApiAggregator.Core.DependencyInjection;
using ApiAggregator.Infrastructure.DependencyInjection;
using ApiAggregator.Sources.GitHub;
using ApiAggregator.Sources.NewsApi;
using ApiAggregator.Sources.OpenMeteo;

var builder = WebApplication.CreateBuilder(args);

// enums as strings ("failed", not 2). The OpenAPI document is built from the minimal-API JSON
// options, not MVC's, so they need the converter too, otherwise Swagger rejects "relevance".
// Strict numbers there make page and pageSize "integer" instead of "integer or string".
var enumsAsStrings = new JsonStringEnumConverter(JsonNamingPolicy.CamelCase);

builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(enumsAsStrings));
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(enumsAsStrings);
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<DocumentInfoTransformer>();
    options.AddDocumentTransformer<BearerSecurityTransformer>();
    options.AddOperationTransformer<BearerSecurityTransformer>();
    options.AddOperationTransformer<AggregateParametersTransformer>();
    options.AddSchemaTransformer<StringEnumSchemaTransformer>();
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddJwtAuthentication();

builder.Services.AddAggregation();
builder.Services.AddAggregatorInfrastructure();

builder.Services.AddOpenMeteoSource().AsAggregatedSource();
builder.Services.AddNewsApiSource().AsAggregatedSource();
builder.Services.AddGitHubSource().AsAggregatedSource();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // UI only, the document comes from AddOpenApi above
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "API Aggregator v1");
        options.DocumentTitle = "API Aggregator";
        options.EnablePersistAuthorization();
        options.EnableTryItOutByDefault();
        options.DisplayRequestDuration();
    });
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
