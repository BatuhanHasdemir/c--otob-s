using BusTicket.Api.Auth;
using BusTicket.Api.Extensions;
using BusTicket.Api.Middleware;
using BusTicket.Application;
using BusTicket.Infrastructure;
using BusTicket.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddConnectingTrips();
builder.Services.AddInfrastructure();
builder.Services.AddApiAuthorization();
builder.Services.AddApiRateLimiting();
builder.Services.AddApiProblemDetails();
builder.Services.AddWebClientCors();
builder.Services.AddApiJson();
builder.Services.AddApiOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "BusTicket API v1"));
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors(CorsExtensions.WebClientPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();

// Deny by default: every controller action requires a signed-in user unless it is marked [AllowAnonymous].
app.MapControllers().RequireAuthorization();

await app.RunAsync();
