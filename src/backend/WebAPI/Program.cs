using Business;
using Database.Context;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddDbContext<FeeLedgerDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddBusinessServices(builder.Configuration.GetConnectionString("Redis"));

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy
        .AllowAnyOrigin()
        .AllowAnyHeader()
        .AllowAnyMethod()));

builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler("/error");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Student Fee & Due Ledger v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseCors();

app.MapControllers();

app.Map("/error", (HttpContext context) =>
    Results.Problem(
        title: "Something went wrong",
        detail: "The request could not be completed. Please try again.",
        statusCode: StatusCodes.Status500InternalServerError));

app.MapGet("/health", (IServiceProvider services) =>
{
    var redis = services.GetService<IConnectionMultiplexer>();

    return Results.Ok(new
    {
        status = "ok",
        cache = redis is null ? "disabled" : redis.IsConnected ? "connected" : "unavailable"
    });
});

app.Run();
