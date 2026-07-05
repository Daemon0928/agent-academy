using AgentAcademy.Core.Services;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OllamaSharp;

namespace AgentAcademy.Infrastructure.Ai;

public static class AiServiceCollectionExtensions
{
    public static IServiceCollection AddAgentAcademyAi(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<AiOptions>(config.GetSection(AiOptions.Section));
        services.AddScoped<AiUsageService>();

        var options = config.GetSection(AiOptions.Section).Get<AiOptions>() ?? new AiOptions();

        switch (options.Provider.ToLowerInvariant())
        {
            case "ollama":
                services.AddSingleton<IChatClient>(_ =>
                    new OllamaApiClient(new Uri(options.Endpoint ?? "http://localhost:11434"), options.Model));
                services.AddScoped<IAnswerGrader, LlmAnswerGrader>();
                break;

            case "gemini":
                if (string.IsNullOrWhiteSpace(options.ApiKey))
                    throw new InvalidOperationException("Ai:Provider is 'gemini' but Ai:ApiKey is not set (use env var Ai__ApiKey).");
                services.AddSingleton<IChatClient>(_ => new GeminiChatClient(options.Model, options.ApiKey));
                services.AddScoped<IAnswerGrader, LlmAnswerGrader>();
                break;

            default:
                services.AddSingleton<IAnswerGrader, NullAnswerGrader>();
                break;
        }

        return services;
    }
}
