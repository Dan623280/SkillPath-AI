using Billing.Application;
using Billing.Infrastructure;
using Billing.Infrastructure.Persistence.Seed;

var builder = WebApplication.CreateBuilder(args);

// Registrar las capas de la aplicación.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Registrar servicios de OpenAPI y Swagger.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Registrar controladores.
builder.Services.AddControllers();

var app = builder.Build();

// Inicializar los planes predeterminados.
using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider
        .GetRequiredService<BillingDataSeeder>();

    await seeder.SeedAsync();
}

// Configurar Swagger para el entorno de desarrollo.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Mapear los controladores.
app.MapControllers();

app.Run();