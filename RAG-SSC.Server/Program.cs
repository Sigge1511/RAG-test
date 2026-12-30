using Microsoft.EntityFrameworkCore;
using RAG_SSC.Server.Data;
using RAG_SSC.Server.Repositories;
using RAG_SSC.Server.Services;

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
            builder.Services.AddDbContext<KnowledgeDbContext>(options =>
                options.UseNpgsql(connectionString, npgsql => npgsql.UseVector()));
            builder.Services.AddScoped<DocumentRepository>();
            builder.Services.AddSingleton<DocumentTextExtractor>();
            builder.Services.AddSingleton<ChunkingService>();
            builder.Services.AddScoped<DocumentIngestionService>();

            // EmbeddingService and RetrievalService are registered together with the AI provider's
            // IEmbeddingGenerator, once one is chosen. The app cannot start with them before that.
            builder.Services.Configure<RetrievalOptions>(builder.Configuration.GetSection("Retrieval"));

            var app = builder.Build();

            // Create or update the database before the app starts serving requests.
            using (var scope = app.Services.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<KnowledgeDbContext>().Database.MigrateAsync();
            }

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
