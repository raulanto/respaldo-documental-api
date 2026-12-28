using ApiRespaldoDocumental.Extensions;
using Serilog;

// Composición de la API. Cada módulo registra sus dependencias en Extensions/*ServiceCollectionExtensions.cs
// y el pipeline HTTP está en Extensions/WebApplicationExtensions.cs.
Log.Logger = LoggingExtensions.CreateBootstrapLogger();

try
{
    // Requerido por ExcelDataReader para soportar codificaciones antiguas si el Excel las usa.
    System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
    QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    builder.Services
        .AddApiPresentation(builder.Configuration, builder.Environment)
        .AddPersistence(builder.Configuration)
        .AddIdentityModule(builder.Configuration)
        .AddAdministrationModule()
        .AddDocumentsModule(builder.Configuration)
        .AddNotificationsModule(builder.Configuration);

    var app = builder.Build();
    app.UseApiPipeline();
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "La aplicación falló al iniciar");
}
finally
{
    Log.CloseAndFlush();
}
