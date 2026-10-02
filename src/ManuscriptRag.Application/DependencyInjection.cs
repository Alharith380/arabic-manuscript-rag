using FluentValidation;
using ManuscriptRag.Application.Common.Behaviors;
using ManuscriptRag.Application.Configuration;
using ManuscriptRag.Application.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace ManuscriptRag.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));

        services.AddSingleton<ChunkingService>(sp =>
        {
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ChunkingOptions>>();
            return new ChunkingService(options.Value);
        });

        services.AddSingleton<PromptBuilderService>();
        services.AddSingleton<MarkdownBlockParser>();
        services.AddScoped<RagContextService>();
        services.Configure<RagOptions>(sp => { });

        return services;
    }
}
