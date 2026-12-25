using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces;

public record AiChatCompletionMessage(string Role, string Content);

public record AiChatProviderOptions
{
    public string ProviderCode { get; init; } = null!;

    public string Protocol { get; init; } = "openai";

    public string BaseUrl { get; init; } = null!;

    public string? ApiKey { get; init; }

    public string Model { get; init; } = null!;

    public int? TimeoutSeconds { get; init; }
}

public record AiChatCompletionRequest
{
    public string SystemPrompt { get; init; } = null!;
    public string ContextJson { get; init; } = null!;
    public IReadOnlyList<AiChatCompletionMessage> History { get; init; } = [];
    public string Question { get; init; } = null!;

    public AiChatProviderOptions? Provider { get; init; }

    public string? SessionId { get; init; }

    public bool ThrowOnError { get; init; }
}

public sealed class AiProviderCallException(string message, int? statusCode = null, Exception? inner = null)
    : InvalidOperationException(message, inner)
{
    public int? StatusCode { get; } = statusCode;
}

public record AiChatCompletionResult
{
    public string Content { get; init; } = null!;
    public string Model { get; init; } = "stub";

    public string? ProviderCode { get; init; }

    public int? PromptTokens { get; init; }
    public int? CompletionTokens { get; init; }
}

public record AiEnvironmentFallbackInfo
{
    public bool Configured { get; init; }
    public string? ProviderCode { get; init; }
    public string? Model { get; init; }
}

public record AiProviderTestResult
{
    public bool Success { get; init; }
    public int LatencyMs { get; init; }
    public string? Model { get; init; }
    public string Message { get; init; } = null!;
}

public interface IAiChatCompletionService
{
    Task<AiChatCompletionResult> CompleteAsync(AiChatCompletionRequest request, CancellationToken ct = default);

    Task<AiProviderTestResult> TestAsync(AiChatProviderOptions provider, CancellationToken ct = default);

    AiEnvironmentFallbackInfo EnvironmentInfo { get; }
}
