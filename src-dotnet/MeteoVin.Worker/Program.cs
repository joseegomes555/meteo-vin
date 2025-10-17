using Microsoft.AspNetCore.Builder;

var builder = WebApplication.CreateBuilder(args);

// Worker (BackgroundService) vai buscar e limpa os dados do IPMA
builder.Services.AddHostedService<IpmaFetcherService>();

// CORS aberto para o KNIME
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseCors();

// Endpoints mínimos
app.MapGet("/", () => Results.Redirect("/weather/braga.csv"));

app.MapGet("/weather/braga.csv", () =>
{
    var path = Path.Combine(AppContext.BaseDirectory, "data", "braga.csv");
    return File.Exists(path)
        ? Results.File(path, "text/csv", "braga.csv")
        : Results.NotFound("Ainda sem dados. Aguarda alguns segundos e volta a carregar a página.");
});

app.MapGet("/weather/braga.json", () =>
{
    var path = Path.Combine(AppContext.BaseDirectory, "data", "braga.json");
    return File.Exists(path)
        ? Results.File(path, "application/json", "braga.json")
        : Results.NotFound();
});

app.Run();
