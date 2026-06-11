using Scalar.AspNetCore;
using OllamaSharp;

var builder = WebApplication.CreateBuilder(args);

// Lấy config từ appsettings
var ollamaUrl = builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
var ollamaModel = builder.Configuration["Ollama:Model"] ?? "llama3";

builder.Services.AddSingleton<IOllamaApiClient>(sp =>
{
    var httpClient = new HttpClient()
    {
        BaseAddress = new Uri(ollamaUrl),
        Timeout = TimeSpan.FromMinutes(10) 
    };

    // Truyền httpClient custom vào OllamaApiClient
    var client = new OllamaApiClient(httpClient)
    {
        SelectedModel = ollamaModel
    };

    return client;
});

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
