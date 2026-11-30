using Api.Contracts;
using Api.Endpoints;
using Api.Middleware;
using Api.Validators;
using Core;
using Core.Abstractions;
using Core.Storage;
using FluentValidation;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

// Гарантує 400 (а не 500) при порожньому тілі або невалідному JSON навіть у Development
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);

builder.Services.AddScoped<IValidator<SaveOrderRequest>, SaveOrderRequestValidator>();
builder.Services.AddSingleton<IOrderStore>(_ => new InMemoryOrderStore(SampleData.Orders()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" }))
    .WithTags("System")
    .WithSummary("Перевірка стану API");

app.MapOrders();

app.Run();

public partial class Program;