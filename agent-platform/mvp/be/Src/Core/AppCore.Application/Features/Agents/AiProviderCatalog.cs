using System;
using System.Collections.Generic;
using System.Linq;

namespace AppCore.Application.Features.Agents;

public static class AiProviderProtocols
{
    public const string OpenAi = "openai";
    public const string OpenAiResponses = "openai_responses";
    public const string Anthropic = "anthropic";

    public static string Normalize(string? protocol) =>
        string.IsNullOrWhiteSpace(protocol) ? OpenAi : protocol.Trim().ToLowerInvariant();
}

public sealed record AiProviderModelPreset(string Id, string Label, string? Protocol = null);

public sealed record AiProviderPreset
{
    public string Code { get; init; } = null!;
    public string DisplayName { get; init; } = null!;

    public string Protocol { get; init; } = AiProviderProtocols.OpenAi;

    public string BaseUrl { get; init; } = string.Empty;

    public string? DocsUrl { get; init; }
    public string? DefaultModel { get; init; }

    public string? ApiKeyHint { get; init; }

    public bool KeyOptional { get; init; }

    public IReadOnlyList<AiProviderModelPreset> Models { get; init; } = [];

    public string? Note { get; init; }
}

public static class AiProviderCatalog
{
    public static IReadOnlyList<AiProviderPreset> All { get; } =
    [
        new()
        {
            Code = "opencode_zen",
            DisplayName = "OpenCode Zen",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://opencode.ai/zen/v1",
            DocsUrl = "https://opencode.ai/docs/zen",
            DefaultModel = "claude-sonnet-4-5",
            ApiKeyHint = "API key tạo tại opencode.ai/auth (billing pay-as-you-go)",
            Note = "Gateway model đã kiểm định bởi đội OpenCode — Claude, GPT, Gemini... dùng chung 1 key",
            Models =
            [
                new("claude-sonnet-4-5", "Claude Sonnet 4.5", AiProviderProtocols.Anthropic),
                new("claude-haiku-4-5", "Claude Haiku 4.5", AiProviderProtocols.Anthropic),
                new("claude-opus-4-5", "Claude Opus 4.5", AiProviderProtocols.Anthropic),
                new("gpt-5.2", "GPT 5.2", AiProviderProtocols.OpenAiResponses),
                new("gpt-5.4-mini", "GPT 5.4 Mini", AiProviderProtocols.OpenAiResponses),
                new("deepseek-v4.1-flash", "DeepSeek V4.1 Flash"),
                new("kimi-k3", "Kimi K3"),
                new("kimi-k2.7-code", "Kimi K2.7 Code"),
                new("glm-5.3", "GLM 5.3"),
                new("minimax-m3", "MiniMax M3"),
                new("qwen3.8-max", "Qwen3.8 Max", AiProviderProtocols.Anthropic),
                new("grok-4.7", "Grok 4.7", AiProviderProtocols.OpenAiResponses),
                new("big-pickle", "Big Pickle (free)"),
                new("space-bunny-free", "Space Bunny Free"),
            ],
        },
        new()
        {
            Code = "opencode_go",
            DisplayName = "OpenCode Go",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://opencode.ai/zen/go/v1",
            DocsUrl = "https://opencode.ai/docs/go",
            DefaultModel = "deepseek-v4.1-flash",
            ApiKeyHint = "API key của gói Go/Go Plus (opencode.ai/auth)",
            Note = "Gói subscription $10/tháng — model open-source giá rẻ, cùng hạ tầng Zen",
            Models =
            [
                new("deepseek-v4.1-flash", "DeepSeek V4.1 Flash"),
                new("deepseek-v4-pro", "DeepSeek V4 Pro"),
                new("deepseek-v4-flash", "DeepSeek V4 Flash"),
                new("kimi-k3", "Kimi K3"),
                new("kimi-k2.7-code", "Kimi K2.7 Code"),
                new("kimi-k2.6", "Kimi K2.6"),
                new("glm-5.3-flash", "GLM 5.3 Flash"),
                new("glm-5.3", "GLM 5.3"),
                new("glm-5.2", "GLM 5.2"),
                new("minimax-m3", "MiniMax M3", AiProviderProtocols.Anthropic),
                new("minimax-m2.7", "MiniMax M2.7", AiProviderProtocols.Anthropic),
                new("qwen3.8-max", "Qwen3.8 Max", AiProviderProtocols.Anthropic),
                new("qwen3.8-flash", "Qwen3.8 Flash", AiProviderProtocols.Anthropic),
                new("grok-4.7", "Grok 4.7", AiProviderProtocols.OpenAiResponses),
                new("gpt-6-luna", "GPT 6 Luna", AiProviderProtocols.OpenAiResponses),
                new("gpt-5.6-luna", "GPT 5.6 Luna", AiProviderProtocols.OpenAiResponses),
                new("longcat-2.0", "LongCat 2.0"),
                new("hy3", "Hy3"),
                new("mimo-v2.6-flash", "MiMo V2.6 Flash"),
                new("mimo-v2.6-pro", "MiMo V2.6 Pro"),
            ],
        },
        new()
        {
            Code = "deepseek",
            DisplayName = "DeepSeek (platform.deepseek.com)",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://api.deepseek.com/v1",
            DocsUrl = "https://api-docs.deepseek.com",
            DefaultModel = "deepseek-chat",
            ApiKeyHint = "sk-...",
            Models =
            [
                new("deepseek-chat", "DeepSeek Chat"),
                new("deepseek-reasoner", "DeepSeek Reasoner"),
            ],
        },
        new()
        {
            Code = "anthropic",
            DisplayName = "Anthropic (Claude)",
            Protocol = AiProviderProtocols.Anthropic,
            BaseUrl = "https://api.anthropic.com/v1",
            DocsUrl = "https://docs.anthropic.com",
            DefaultModel = "claude-sonnet-4-5",
            ApiKeyHint = "sk-ant-...",
            Models =
            [
                new("claude-opus-4-5", "Claude Opus 4.5"),
                new("claude-sonnet-4-5", "Claude Sonnet 4.5"),
                new("claude-haiku-4-5", "Claude Haiku 4.5"),
            ],
        },
        new()
        {
            Code = "openai",
            DisplayName = "OpenAI",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://api.openai.com/v1",
            DocsUrl = "https://platform.openai.com/docs",
            DefaultModel = "gpt-4.1-mini",
            ApiKeyHint = "sk-...",
            Models =
            [
                new("gpt-5.2", "GPT 5.2"),
                new("gpt-5.1", "GPT 5.1"),
                new("gpt-4.1", "GPT 4.1"),
                new("gpt-4.1-mini", "GPT 4.1 Mini"),
                new("gpt-4o", "GPT-4o"),
                new("gpt-4o-mini", "GPT-4o Mini"),
                new("o4-mini", "o4-mini"),
            ],
        },
        new()
        {
            Code = "gemini",
            DisplayName = "Google Gemini",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://generativelanguage.googleapis.com/v1beta/openai",
            DocsUrl = "https://ai.google.dev/gemini-api/docs/openai",
            DefaultModel = "gemini-2.5-flash",
            ApiKeyHint = "AIza...",
            Note = "Dùng lớp tương thích OpenAI của Gemini (khuyến nghị cho key API)",
            Models =
            [
                new("gemini-2.5-flash", "Gemini 2.5 Flash"),
                new("gemini-2.5-flash-lite", "Gemini 2.5 Flash Lite"),
                new("gemini-2.5-pro", "Gemini 2.5 Pro"),
                new("gemini-3-flash", "Gemini 3 Flash"),
                new("gemini-3.1-pro", "Gemini 3.1 Pro"),
            ],
        },
        new()
        {
            Code = "kimi",
            DisplayName = "Kimi (Moonshot AI)",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://api.moonshot.ai/v1",
            DocsUrl = "https://platform.moonshot.ai/docs",
            DefaultModel = "kimi-k2-turbo-preview",
            ApiKeyHint = "sk-...",
            Models =
            [
                new("kimi-k2-turbo-preview", "Kimi K2 Turbo"),
                new("kimi-k2-0905-preview", "Kimi K2 0905"),
                new("moonshot-v1-128k", "Moonshot v1 128k"),
                new("moonshot-v1-32k", "Moonshot v1 32k"),
            ],
        },
        new()
        {
            Code = "openrouter",
            DisplayName = "OpenRouter",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://openrouter.ai/api/v1",
            DocsUrl = "https://openrouter.ai/docs",
            DefaultModel = "openai/gpt-4o-mini",
            ApiKeyHint = "sk-or-...",
            Note = "Một key dùng được hàng trăm model của nhiều hãng",
            Models =
            [
                new("anthropic/claude-sonnet-4.5", "Claude Sonnet 4.5"),
                new("openai/gpt-4o-mini", "GPT-4o Mini"),
                new("google/gemini-2.5-flash", "Gemini 2.5 Flash"),
                new("deepseek/deepseek-chat", "DeepSeek Chat"),
                new("moonshotai/kimi-k2", "Kimi K2"),
            ],
        },
        new()
        {
            Code = "groq",
            DisplayName = "Groq",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://api.groq.com/openai/v1",
            DocsUrl = "https://console.groq.com/docs",
            DefaultModel = "openai/gpt-oss-120b",
            ApiKeyHint = "gsk_...",
            Note = "Suy luận nhanh (LPU) cho model open-source",
            Models =
            [
                new("openai/gpt-oss-120b", "GPT-OSS 120B"),
                new("openai/gpt-oss-20b", "GPT-OSS 20B"),
                new("llama-3.3-70b-versatile", "Llama 3.3 70B"),
                new("llama-3.1-8b-instant", "Llama 3.1 8B"),
            ],
        },
        new()
        {
            Code = "xai",
            DisplayName = "xAI (Grok)",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://api.x.ai/v1",
            DocsUrl = "https://docs.x.ai",
            DefaultModel = "grok-4",
            ApiKeyHint = "xai-...",
            Models =
            [
                new("grok-4.5", "Grok 4.5"),
                new("grok-4", "Grok 4"),
                new("grok-3-mini", "Grok 3 Mini"),
            ],
        },
        new()
        {
            Code = "mistral",
            DisplayName = "Mistral AI",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://api.mistral.ai/v1",
            DocsUrl = "https://docs.mistral.ai",
            DefaultModel = "mistral-small-latest",
            ApiKeyHint = "API key tại console.mistral.ai",
            Models =
            [
                new("mistral-large-latest", "Mistral Large"),
                new("mistral-small-latest", "Mistral Small"),
                new("codestral-latest", "Codestral"),
                new("open-mistral-nemo", "Mistral Nemo"),
            ],
        },
        new()
        {
            Code = "qwen",
            DisplayName = "Qwen (Alibaba DashScope)",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://dashscope-intl.aliyuncs.com/compatible-mode/v1",
            DocsUrl = "https://www.alibabacloud.com/help/en/model-studio",
            DefaultModel = "qwen-plus",
            ApiKeyHint = "sk-...",
            Models =
            [
                new("qwen-max", "Qwen Max"),
                new("qwen-plus", "Qwen Plus"),
                new("qwen-turbo", "Qwen Turbo"),
                new("qwen3-coder-plus", "Qwen3 Coder Plus"),
            ],
        },
        new()
        {
            Code = "zai",
            DisplayName = "Z.AI (GLM)",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "https://api.z.ai/api/paas/v4",
            DocsUrl = "https://docs.z.ai",
            DefaultModel = "glm-5",
            ApiKeyHint = "API key tại z.ai/manage-apikey",
            Models =
            [
                new("glm-5", "GLM 5"),
                new("glm-4.7", "GLM 4.7"),
                new("glm-4.6", "GLM 4.6"),
            ],
        },
        new()
        {
            Code = "ollama",
            DisplayName = "Ollama (chạy nội bộ)",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = "http://localhost:11434/v1",
            DocsUrl = "https://docs.ollama.com",
            DefaultModel = "qwen3",
            KeyOptional = true,
            Note = "Model chạy trên máy chủ nội bộ — không cần API key",
            Models =
            [
                new("qwen3", "Qwen 3"),
                new("llama3.1", "Llama 3.1"),
                new("deepseek-r1", "DeepSeek R1"),
                new("gpt-oss:20b", "GPT-OSS 20B"),
            ],
        },
        new()
        {
            Code = "custom",
            DisplayName = "Khác (OpenAI-compatible)",
            Protocol = AiProviderProtocols.OpenAi,
            BaseUrl = string.Empty,
            DefaultModel = null,
            ApiKeyHint = "API key của nhà cung cấp",
            Note = "Cho gateway/proxy/self-host tương thích OpenAI — bắt buộc nhập Base URL",
            Models = [],
        },
    ];

    private static readonly Dictionary<string, AiProviderPreset> ByCode =
        All.ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, AiProviderPreset> ByCodeWithAliases =
        BuildAliasMap();

    private static Dictionary<string, AiProviderPreset> BuildAliasMap()
    {
        var map = new Dictionary<string, AiProviderPreset>(ByCode, StringComparer.OrdinalIgnoreCase);
        map.TryAdd("opencode", ByCode["opencode_zen"]);
        map.TryAdd("open_code", ByCode["opencode_zen"]);
        map.TryAdd("moonshot", ByCode["kimi"]);
        map.TryAdd("google", ByCode["gemini"]);
        map.TryAdd("claude", ByCode["anthropic"]);
        return map;
    }

    public static AiProviderPreset? Find(string? code) =>
        !string.IsNullOrWhiteSpace(code) && ByCodeWithAliases.TryGetValue(code.Trim(), out var preset)
            ? preset
            : null;

    public static string ResolveProtocol(string? providerCode, string? model)
    {
        var preset = Find(providerCode);
        if (preset is null)
            return AiProviderProtocols.OpenAi;

        if (!string.IsNullOrWhiteSpace(model))
        {
            var modelPreset = preset.Models.FirstOrDefault(
                m => string.Equals(m.Id, model.Trim(), StringComparison.OrdinalIgnoreCase));
            if (modelPreset?.Protocol is not null)
                return AiProviderProtocols.Normalize(modelPreset.Protocol);
        }

        return AiProviderProtocols.Normalize(preset.Protocol);
    }

    public static string? ResolveBaseUrl(string? providerCode, string? baseUrlOverride)
    {
        if (!string.IsNullOrWhiteSpace(baseUrlOverride))
            return baseUrlOverride.Trim().TrimEnd('/');
        return Find(providerCode)?.BaseUrl.TrimEnd('/');
    }

    public static string? DisplayName(string? providerCode)
        => Find(providerCode)?.DisplayName ?? providerCode;
}
