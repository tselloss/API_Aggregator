using System.Text.Json;
using System.Text.Json.Serialization;
using ApiAggregator.Api.Auth;
using ApiAggregator.Api.Errors;
using ApiAggregator.Core.DependencyInjection;
using ApiAggregator.Infrastructure.DependencyInjection;
using ApiAggregator.Sources.GitHub;
using ApiAggregator.Sources.NewsApi;
using ApiAggregator.Sources.OpenMeteo;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecurityTransformer>();
    options.AddOperationTransformer<BearerSecurityTransformer>();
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
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
