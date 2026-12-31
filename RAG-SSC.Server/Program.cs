using System.ClientModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using OpenAI;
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

            // The API key is a user secret. It is read on first use, so the app also starts without one.
            // Google's API is OpenAI-compatible, so the OpenAI client is used to call it.
            var gemini = builder.Configuration.GetSection("Gemini");
            builder.Services.AddSingleton(_ => new OpenAIClient(
                new ApiKeyCredential(gemini["ApiKey"]
                    ?? throw new InvalidOperationException("The setting 'Gemini:ApiKey' is missing.")),
                new OpenAIClientOptions { Endpoint = new Uri(gemini["BaseUrl"]!) }));
            builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(services =>
                services.GetRequiredService<OpenAIClient>()
                    .GetEmbeddingClient(gemini["EmbeddingModel"])
                    .AsIEmbeddingGenerator());
            builder.Services.AddSingleton<IChatClient>(services =>
                services.GetRequiredService<OpenAIClient>()
                    .GetChatClient(gemini["ChatModel"])
                    .AsIChatClient());
            builder.Services.Configure<RetrievalOptions>(builder.Configuration.GetSection("Retrieval"));
            builder.Services.AddScoped<EmbeddingService>();
            builder.Services.AddScoped<RetrievalService>();
            builder.Services.AddScoped<ChatService>();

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
