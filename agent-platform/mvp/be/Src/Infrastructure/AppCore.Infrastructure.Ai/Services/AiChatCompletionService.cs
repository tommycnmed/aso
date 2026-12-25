using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AppCore.Application.Features.Agents;
using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Ai.Settings;
using Microsoft.Extensions.Logging;

namespace AppCore.Infrastructure.Ai.Services;

public class AiChatCompletionService : IAiChatCompletionService
{
    private const int DefaultTimeoutSeconds = 60;

    private const string ClientUserAgent = "agent-platform/1.0";

    private static readonly HttpClient Http = new();

    private readonly AiSettings _settings;
    private readonly ILogger<AiChatCompletionService>? _logger;

    public AiChatCompletionService(AiSettings settings, ILogger<AiChatCompletionService>? logger = null)
    {
        _settings = settings;
        _logger = logger;
    }

    public AiEnvironmentFallbackInfo EnvironmentInfo => new()
    {
        Configured = !string.IsNullOrWhiteSpace(_settings.ApiKey) && !string.IsNullOrWhiteSpace(_settings.BaseUrl),
        ProviderCode = null,
        Model = string.IsNullOrWhiteSpace(_settings.Model) ? null : _settings.Model,
    };

    public async Task<AiChatCompletionResult> CompleteAsync(AiChatCompletionRequest request, CancellationToken ct = default)
    {
        var target = ResolveTarget(request.Provider);
        if (target is null || (target.ApiKey is null && !target.KeyOptional))
        {
            if (request.ThrowOnError)
                throw new AiProviderCallException("Chưa cấu hình AI provider (hoặc thiếu API key).");
            return StubAnswerBuilder.Build(request);
        }

        try
        {
            return await CallAsync(target, request, ct);
        }
        catch (Exception ex) when (request.ThrowOnError && ex is not AiProviderCallException
                                   && (ex is not OperationCanceledException || !ct.IsCancellationRequested))
        {
            throw new AiProviderCallException($"Gọi AI provider \"{target.ProviderCode}\" thất bại: {Truncate(ex.Message, 400)}", null, ex);
        }
        catch (Exception ex) when (!request.ThrowOnError && (ex is not OperationCanceledException || !ct.IsCancellationRequested))
        {
            _logger?.LogWarning(ex, "Gọi AI provider {Provider} thất bại — trả lời tạm bằng stub từ snapshot.", target.ProviderCode);
            var stub = StubAnswerBuilder.Build(request);
            return stub with
            {
                Content = $"_Không gọi được AI provider \"{target.ProviderCode}\" ({ex.GetType().Name}: {Truncate(ex.Message, 200)}) — trả lời tạm từ dữ liệu._\n\n{stub.Content}",
                ProviderCode = target.ProviderCode,
            };
        }
    }

    public async Task<AiProviderTestResult> TestAsync(AiChatProviderOptions provider, CancellationToken ct = default)
    {
        var target = ResolveTarget(provider);
        if (target is null)
            return new AiProviderTestResult { Success = false, Message = "Thiếu Base URL hoặc model của kết nối." };
        if (target.ApiKey is null && !target.KeyOptional)
            return new AiProviderTestResult { Success = false, Message = "Kết nối chưa có API key." };

        var request = new AiChatCompletionRequest
        {
            SystemPrompt = "Bạn là trợ lý kiểm tra kết nối. Hãy trả lời ngắn gọn.",
            ContextJson = "{}",
            History = [],
            Question = "ping — trả lời đúng một từ: pong",
            SessionId = $"conn-test-{Guid.NewGuid():N}",
        };

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await CallAsync(target, request, ct);
            stopwatch.Stop();
            var latency = (int)stopwatch.ElapsedMilliseconds;
            return new AiProviderTestResult
            {
                Success = true,
                LatencyMs = latency,
                Model = result.Model,
                Message = $"OK · {latency}ms · model {result.Model}",
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            stopwatch.Stop();
            return new AiProviderTestResult
            {
                Success = false,
                LatencyMs = (int)stopwatch.ElapsedMilliseconds,
                Model = target.Model,
                Message = $"Lỗi: {Truncate(ex.Message, 300)}",
            };
        }
    }

    private sealed record ProviderTarget(
        string ProviderCode,
        string Protocol,
        string BaseUrl,
        string? ApiKey,
        string Model,
        int TimeoutSeconds,
        bool KeyOptional);

    private ProviderTarget? ResolveTarget(AiChatProviderOptions? provider)
    {
        if (provider is not null
            && !string.IsNullOrWhiteSpace(provider.BaseUrl)
            && !string.IsNullOrWhiteSpace(provider.Model))
        {
            var preset = AiProviderCatalog.Find(provider.ProviderCode);
            return new ProviderTarget(
                ProviderCode: string.IsNullOrWhiteSpace(provider.ProviderCode) ? "custom" : provider.ProviderCode.Trim(),
                Protocol: AiProviderProtocols.Normalize(provider.Protocol),
                BaseUrl: provider.BaseUrl.TrimEnd('/'),
                ApiKey: string.IsNullOrWhiteSpace(provider.ApiKey) ? null : provider.ApiKey.Trim(),
                Model: provider.Model.Trim(),
                TimeoutSeconds: provider.TimeoutSeconds is > 0 ? provider.TimeoutSeconds.Value : DefaultTimeoutSeconds,
                KeyOptional: preset?.KeyOptional ?? false);
        }

        if (!string.IsNullOrWhiteSpace(_settings.ApiKey)
            && !string.IsNullOrWhiteSpace(_settings.BaseUrl)
            && !string.IsNullOrWhiteSpace(_settings.Model))
        {
            return new ProviderTarget(
                ProviderCode: "env",
                Protocol: AiProviderProtocols.OpenAi,
                BaseUrl: _settings.BaseUrl.TrimEnd('/'),
                ApiKey: _settings.ApiKey.Trim(),
                Model: _settings.Model.Trim(),
                TimeoutSeconds: _settings.TimeoutSeconds > 0 ? _settings.TimeoutSeconds : DefaultTimeoutSeconds,
                KeyOptional: false);
        }

        return null;
    }

    private async Task<AiChatCompletionResult> CallAsync(
        ProviderTarget target,
        AiChatCompletionRequest request,
        CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(target.TimeoutSeconds));

        var sessionId = string.IsNullOrWhiteSpace(request.SessionId)
            ? $"agent-platform-{Guid.NewGuid():N}"
            : request.SessionId!;

        var (content, model, promptTokens, completionTokens) = target.Protocol switch
        {
            AiProviderProtocols.Anthropic => await CallAnthropicAsync(target, request, sessionId, timeoutCts.Token),
            AiProviderProtocols.OpenAiResponses => await CallOpenAiResponsesAsync(target, request, sessionId, timeoutCts.Token),
            _ => await CallOpenAiChatAsync(target, request, sessionId, timeoutCts.Token),
        };

        return new AiChatCompletionResult
        {
            Content = content,
            Model = model,
            ProviderCode = target.ProviderCode,
            PromptTokens = promptTokens,
            CompletionTokens = completionTokens,
        };
    }

    private static async Task<(string Content, string Model, int? PromptTokens, int? CompletionTokens)> CallOpenAiChatAsync(
        ProviderTarget target,
        AiChatCompletionRequest request,
        string sessionId,
        CancellationToken ct)
    {
        var messages = new List<object>
        {
            new { role = "system", content = BuildSystemContent(request) },
        };
        messages.AddRange(request.History.Select(h => (object)new { role = h.Role, content = h.Content }));
        messages.Add(new { role = "user", content = request.Question });

        var payload = new
        {
            model = target.Model,
            messages,
            temperature = 0.3,
        };

        var body = await PostJsonAsync(target, "chat/completions", payload, withAnthropicHeaders: false, sessionId, ct);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        var content = root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
        var model = root.TryGetProperty("model", out var modelElement) ? modelElement.GetString() : target.Model;
        var (promptTokens, completionTokens) = ReadUsage(root, "prompt_tokens", "completion_tokens");

        return (content.Trim(), string.IsNullOrWhiteSpace(model) ? target.Model : model!, promptTokens, completionTokens);
    }

    private static async Task<(string Content, string Model, int? PromptTokens, int? CompletionTokens)> CallOpenAiResponsesAsync(
        ProviderTarget target,
        AiChatCompletionRequest request,
        string sessionId,
        CancellationToken ct)
    {
        var input = request.History
            .Select(h => new { role = string.Equals(h.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user", content = h.Content })
            .Append(new { role = "user", content = request.Question })
            .ToList();

        var payload = new
        {
            model = target.Model,
            instructions = BuildSystemContent(request),
            input,
            temperature = 0.3,
        };

        var body = await PostJsonAsync(target, "responses", payload, withAnthropicHeaders: false, sessionId, ct);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        var content = ExtractResponsesText(root);
        var model = root.TryGetProperty("model", out var modelElement) ? modelElement.GetString() : target.Model;
        var (promptTokens, completionTokens) = ReadUsage(root, "input_tokens", "output_tokens");

        return (content.Trim(), string.IsNullOrWhiteSpace(model) ? target.Model : model!, promptTokens, completionTokens);
    }

    private static string ExtractResponsesText(JsonElement root)
    {
        if (root.TryGetProperty("output", out var output) && output.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in output.EnumerateArray())
            {
                if (!item.TryGetProperty("content", out var parts) || parts.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("type", out var type)
                        && string.Equals(type.GetString(), "output_text", StringComparison.OrdinalIgnoreCase)
                        && part.TryGetProperty("text", out var text))
                    {
                        return text.GetString() ?? string.Empty;
                    }
                }
            }
        }

        return root.TryGetProperty("output_text", out var direct) ? direct.GetString() ?? string.Empty : string.Empty;
    }

    private static async Task<(string Content, string Model, int? PromptTokens, int? CompletionTokens)> CallAnthropicAsync(
        ProviderTarget target,
        AiChatCompletionRequest request,
        string sessionId,
        CancellationToken ct)
    {
        var messages = request.History
            .Select(h => new { role = string.Equals(h.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user", content = h.Content })
            .Append(new { role = "user", content = request.Question })
            .ToList();

        var payload = new
        {
            model = target.Model,
            max_tokens = 4096,
            system = BuildSystemContent(request),
            messages,
            temperature = 0.3,
        };

        var body = await PostJsonAsync(target, "messages", payload, withAnthropicHeaders: true, sessionId, ct);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        var content = string.Empty;
        if (root.TryGetProperty("content", out var parts) && parts.ValueKind == JsonValueKind.Array)
        {
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("type", out var type)
                    && string.Equals(type.GetString(), "text", StringComparison.OrdinalIgnoreCase)
                    && part.TryGetProperty("text", out var text))
                {
                    content += text.GetString() ?? string.Empty;
                }
            }
        }

        var model = root.TryGetProperty("model", out var modelElement) ? modelElement.GetString() : target.Model;
        var (promptTokens, completionTokens) = ReadUsage(root, "input_tokens", "output_tokens");

        return (content.Trim(), string.IsNullOrWhiteSpace(model) ? target.Model : model!, promptTokens, completionTokens);
    }

    private static string BuildSystemContent(AiChatCompletionRequest request)
        => $"{request.SystemPrompt}\n\nDỮ LIỆU SNAPSHOT (JSON):\n{request.ContextJson}";

    private static bool IsOpenCodeGateway(ProviderTarget target)
        => string.Equals(target.ProviderCode, "opencode_go", StringComparison.OrdinalIgnoreCase)
           || string.Equals(target.ProviderCode, "opencode_zen", StringComparison.OrdinalIgnoreCase)
           || target.BaseUrl.Contains("opencode.ai", StringComparison.OrdinalIgnoreCase);

    private static async Task<string> PostJsonAsync(
        ProviderTarget target,
        string path,
        object payload,
        bool withAnthropicHeaders,
        string sessionId,
        CancellationToken ct)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{target.BaseUrl}/{path}")
        {
            Content = JsonContent.Create(payload),
        };

        if (target.ApiKey is not null)
        {
            httpRequest.Headers.TryAddWithoutValidation("x-api-key", target.ApiKey);
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", target.ApiKey);
        }

        if (withAnthropicHeaders)
        {
            httpRequest.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
        }

        if (IsOpenCodeGateway(target))
        {
            httpRequest.Headers.TryAddWithoutValidation("x-opencode-session", sessionId);
            httpRequest.Headers.TryAddWithoutValidation("User-Agent", ClientUserAgent);
        }

        using var response = await Http.SendAsync(httpRequest, HttpCompletionOption.ResponseContentRead, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
            throw new AiProviderCallException($"provider trả lỗi {(int)response.StatusCode}: {Truncate(body, 400)}", (int)response.StatusCode);

        return body;
    }

    private static (int? PromptTokens, int? CompletionTokens) ReadUsage(JsonElement root, string promptProperty, string completionProperty)
    {
        int? promptTokens = null;
        int? completionTokens = null;

        if (root.TryGetProperty("usage", out var usage))
        {
            if (usage.TryGetProperty(promptProperty, out var prompt) && prompt.TryGetInt32(out var promptValue))
                promptTokens = promptValue;
            if (usage.TryGetProperty(completionProperty, out var completion) && completion.TryGetInt32(out var completionValue))
                completionTokens = completionValue;
        }

        return (promptTokens, completionTokens);
    }

    private static string Truncate(string text, int max)
        => text.Length <= max ? text : text[..max] + "…";
}
