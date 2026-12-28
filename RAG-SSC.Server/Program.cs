using RAG_SSC.Infrastructure;

namespace RAG_SSC.Server
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            builder.Services.AddControllers();
            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi();

            var connectionString = builder.Configuration.GetConnectionString("KnowledgeDb")
                ?? throw new InvalidOperationException("Connection string 'KnowledgeDb' is missing.");
            builder.Services.AddInfrastructure(connectionString);

            var app = builder.Build();

            // Create or update the database before the app starts serving requests.
            await app.Services.InitializeDatabaseAsync(seed: app.Environment.IsDevelopment());

            app.UseDefaultFiles();
            app.MapStaticAssets();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
            }

            app.UseHttpsRedirection();

            app.UseAuthorization();


            app.MapControllers();

            app.MapFallbackToFile("/index.html");

            await app.RunAsync();
        }
    }
}
