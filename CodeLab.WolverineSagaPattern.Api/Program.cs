using CodeLab.WolverineSagaPattern.Api.Data;
using CodeLab.WolverineSagaPattern.Api.Features.Onboarding;
using CodeLab.WolverineSagaPattern.Api.Features.Register;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Wolverine;
using Wolverine.Postgresql;
using Wolverine.RabbitMQ;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("user-mgmt");

builder.Host.UseWolverine(options =>
{
    options.UseRabbitMqUsingNamedConnection("rmq")
        .AutoProvision()
        .UseConventionalRouting();

    options.Policies.DisableConventionalLocalRouting();

    options.PersistMessagesWithPostgresql(connectionString);
});

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource("Wolverine"));

// Add DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    // Apply migrations at startup
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.Migrate();
}

app.MapPost("users", async (RegisterUser command, IMessageBus bus) =>
{
    var userId = await bus.InvokeAsync<Guid>(command);

    return Results.Ok(new { userId });
});

app.MapPost("users/{id:guid}/verify-email", async (VerifyUserEmail command, IMessageBus bus) =>
{
    await bus.PublishAsync(new VerifyUserEmail(command.Id));

    return Results.Accepted();
});

app.UseHttpsRedirection();

app.Run();