using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AppCore.Application.Features.Skills;

public sealed record SkillLayer(string Label, IReadOnlyDictionary<string, string> Values, string? ExtraInstructions);

public sealed record RenderedSkill(
    string SkillMd,
    IReadOnlyDictionary<string, string> Files,
    IReadOnlyList<string> MissingParameters,
    IReadOnlyDictionary<string, string> ParameterValues);

public static partial class SkillRenderer
{
    public const int MaxParameterValueLength = 500;
    public const int MaxExtraInstructionsLength = 4000;

    public static RenderedSkill Render(
        string skillMd,
        IReadOnlyDictionary<string, string> files,
        IReadOnlyList<SkillParameter> parameters,
        IReadOnlyList<SkillLayer> layers)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in parameters.Where(p => p.Default is not null))
            values[p.Key] = p.Default!;

        var declared = parameters.Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var layer in layers)
            foreach (var (key, value) in layer.Values.Where(v => declared.Contains(v.Key)))
                values[key] = Truncate(value);

        var missing = parameters.Where(p => p.Required && !values.ContainsKey(p.Key)).Select(p => p.Key).ToList();

        string Substitute(string text) => Placeholder().Replace(text,
            m => values.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);

        var md = Substitute(skillMd);
        foreach (var layer in layers.Where(l => !string.IsNullOrWhiteSpace(l.ExtraInstructions)))
            md = md.TrimEnd() + $"\n\n## Hướng dẫn bổ sung — {layer.Label}\n\n{Substitute(layer.ExtraInstructions!.Trim())}\n";

        var rendered = files.ToDictionary(
            f => f.Key,
            f => f.Key == SkillPackage.ParametersFile ? f.Value : Substitute(f.Value),
            StringComparer.Ordinal);
        return new RenderedSkill(md, rendered, missing, values);
    }

    public static string? ValidateValue(SkillParameter parameter, string? value)
    {
        value ??= "";
        if (value.Length > MaxParameterValueLength)
            return $"'{parameter.Key}' tối đa {MaxParameterValueLength} ký tự.";
        if (value.Any(c => char.IsControl(c) && c is not ('\n' or '\t')))
            return $"'{parameter.Key}' chứa ký tự điều khiển.";
        return parameter.Type switch
        {
            "number" when !decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out _)
                => $"'{parameter.Key}' phải là số.",
            "boolean" when value is not ("true" or "false") => $"'{parameter.Key}' phải là true hoặc false.",
            _ => null,
        };
    }

    private static string Truncate(string value)
        => value.Length <= MaxParameterValueLength ? value : value[..MaxParameterValueLength];

    [GeneratedRegex(@"\{\{\s*([a-z][a-z0-9_]{0,39})\s*\}\}")]
    private static partial Regex Placeholder();
}
