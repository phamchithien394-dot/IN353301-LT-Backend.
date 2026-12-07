using EduHub.EmailWorker;

// Generic Host without a web server: it only runs the background service until Ctrl+C / docker stop.
var builder = Host.CreateApplicationBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:Default");
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddHostedService<EmailWorker>();

builder.Build().Run();
