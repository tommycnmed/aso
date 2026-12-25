using AppCore.Application.Features.DashboardStudio;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities.Skills;
using AppCore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Skills;

public static class SkillStatuses
{
    public const string Draft = "draft";
    public const string Published = "published";
    public const string Archived = "archived";
}

public static class SkillTargets
{
    public const string Tenant = "tenant";
    public const string SubTenant = "sub_tenant";
    public const string Department = "department";
    public const string User = "user";

    public static readonly IReadOnlySet<string> Assignable = new HashSet<string> { Tenant, SubTenant, Department, User };
    public static readonly IReadOnlySet<string> Customizable = new HashSet<string> { Tenant, SubTenant, Department };

    public static int Rank(string type) => type switch { User => 4, Department => 3, SubTenant => 2, _ => 1 };
}

public static class CustomizationStatuses
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
}

public record SkillListItemDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string Status { get; init; } = null!;
    public int LatestVersion { get; init; }
    public int? PublishedVersion { get; init; }
    public int AssignmentCount { get; init; }
    public int PendingCustomizations { get; init; }
    public DateTimeOffset? LastModified { get; init; }
}

public sealed record SkillVersionDto
{
    public int Version { get; init; }
    public string Status { get; init; } = null!;
    public string Checksum { get; init; } = null!;
    public string? Changelog { get; init; }
    public int FileCount { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
    public DateTimeOffset Created { get; init; }
}

public sealed record SkillAssignmentDto
{
    public Guid? Id { get; init; }
    public string TargetType { get; init; } = null!;
    public string TargetValue { get; init; } = "";
    public bool Enabled { get; init; } = true;
    public int? PinnedVersion { get; init; }
}

public sealed record SkillCustomizationDto
{
    public Guid Id { get; init; }
    public Guid SkillId { get; init; }
    public string ScopeType { get; init; } = null!;
    public string ScopeValue { get; init; } = "";
    public Dictionary<string, string> ParameterValues { get; init; } = [];
    public string? ExtraInstructions { get; init; }
    public string Status { get; init; } = null!;
    public string? ReviewedBy { get; init; }
    public string? ReviewNote { get; init; }
    public DateTimeOffset? LastModified { get; init; }
}

public sealed record SkillDetailDto : SkillListItemDto
{
    public List<SkillVersionDto> Versions { get; init; } = [];
    public List<SkillParameter> Parameters { get; init; } = [];
    public List<SkillAssignmentDto> Assignments { get; init; } = [];
    public List<SkillCustomizationDto> Customizations { get; init; } = [];
}

public sealed record SkillVersionContentDto
{
    public int Version { get; init; }
    public string Status { get; init; } = null!;
    public string SkillMd { get; init; } = null!;
    public Dictionary<string, string> Files { get; init; } = [];
    public List<SkillParameter> Parameters { get; init; } = [];
}

public sealed record SkillImportResultDto
{
    public SkillDetailDto Skill { get; init; } = null!;
    public int Version { get; init; }
    public bool CreatedSkill { get; init; }
    public bool ReplacedDraft { get; init; }
    public List<string> Warnings { get; init; } = [];
}

public sealed record SkillDiffDto
{
    public int From { get; init; }
    public int To { get; init; }
    public List<string> Added { get; init; } = [];
    public List<string> Removed { get; init; } = [];
    public List<string> Modified { get; init; } = [];
}

public sealed record MySkillDto
{
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string Description { get; init; } = null!;
    public int Version { get; init; }
    public bool Customized { get; init; }
}

public sealed record MySkillContentDto
{
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string Description { get; init; } = null!;
    public int Version { get; init; }
    public bool Customized { get; init; }
    public string SkillMd { get; init; } = null!;
    public List<string> Files { get; init; } = [];
    public List<string> MissingParameters { get; init; } = [];
}

public sealed record MySkillFileDto(string Path, string Content);

public sealed record SkillExportDto(string FileName, byte[] Content);

public sealed record ListSkillsQuery : IRequest<BaseResult<List<SkillListItemDto>>>;

public sealed record GetSkillQuery(Guid Id) : IRequest<BaseResult<SkillDetailDto>>;

public sealed record ImportSkillCommand : IRequest<BaseResult<SkillImportResultDto>>
{
    public Guid? SkillId { get; init; }
    public Dictionary<string, string>? Files { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public Stream? Zip { get; init; }
    public string? Changelog { get; init; }
}

public sealed record GetSkillVersionQuery(Guid SkillId, int Version) : IRequest<BaseResult<SkillVersionContentDto>>;

public sealed record DiffSkillVersionsQuery(Guid SkillId, int From, int To) : IRequest<BaseResult<SkillDiffDto>>;

public sealed record PublishSkillVersionCommand(Guid SkillId, int Version) : IRequest<BaseResult<SkillDetailDto>>;

public sealed record SetSkillStatusCommand(Guid Id, string Status) : IRequest<BaseResult<SkillDetailDto>>;

public sealed record DeleteSkillCommand(Guid Id) : IRequest<BaseResult>;

public sealed record SaveSkillAssignmentsCommand : IRequest<BaseResult<List<SkillAssignmentDto>>>
{
    public Guid SkillId { get; set; }
    public List<SkillAssignmentDto> Assignments { get; init; } = [];
}

public sealed record UpsertSkillCustomizationCommand : IRequest<BaseResult<SkillCustomizationDto>>
{
    public Guid SkillId { get; set; }
    public string ScopeType { get; init; } = null!;
    public string ScopeValue { get; init; } = "";
    public Dictionary<string, string> ParameterValues { get; init; } = [];
    public string? ExtraInstructions { get; init; }
}

public sealed record ReviewSkillCustomizationCommand : IRequest<BaseResult<SkillCustomizationDto>>
{
    public Guid Id { get; set; }
    public bool Approve { get; init; }
    public string? Note { get; init; }
}

public sealed record DeleteSkillCustomizationCommand(Guid Id) : IRequest<BaseResult>;

public sealed record PreviewSkillQuery : IRequest<BaseResult<MySkillContentDto>>
{
    public Guid SkillId { get; set; }
    public Guid? SubTenantId { get; init; }
    public List<string> DepartmentCodes { get; init; } = [];
}

public sealed record ListMySkillsQuery : IRequest<BaseResult<List<MySkillDto>>>;

public sealed record GetMySkillQuery(string Code, string Channel) : IRequest<BaseResult<MySkillContentDto>>;

public sealed record GetMySkillFileQuery(string Code, string Path) : IRequest<BaseResult<MySkillFileDto>>;

public sealed record ExportMySkillQuery(string Code) : IRequest<BaseResult<SkillExportDto>>;

internal sealed record ResolvedSkill(Skill Skill, SkillVersion Version, IReadOnlyList<SkillLayer> Layers);

internal static class SkillRules
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Error NotFound() => new(ErrorCode.NotFound, "Không tìm thấy skill.");

    public static Error NoSkill() => new(ErrorCode.NotFound, "Không tìm thấy skill hoặc skill chưa được gán cho bạn.");

    public static Error Denied(string message) => new(ErrorCode.NoPermission, message);

    public static Error Invalid(string message, string? field = null) => new(ErrorCode.FieldDataInvalid, message, field);

    public const string AssignBeforePublishMessage =
        "Cần gán skill cho ít nhất một đối tượng (đang bật) ở tab \"Gán skill\" trước khi xuất bản.";

    public static Task<bool> HasEnabledAssignmentAsync(IApplicationUnitOfWork uow, Guid skillId, CancellationToken ct)
        => uow.Repository<SkillAssignment>().GetQueryable(x => x.SkillId == skillId && x.Enabled && !x.IsDeleted).AnyAsync(ct);

    public static Dictionary<string, string> ReadFiles(string json)
        => JsonSerializer.Deserialize<Dictionary<string, string>>(json, Json) ?? [];

    public static List<SkillParameter> ReadParameters(string json)
        => JsonSerializer.Deserialize<List<SkillParameter>>(json, Json) ?? [];

    public static Dictionary<string, string> ReadValues(string json)
        => JsonSerializer.Deserialize<Dictionary<string, string>>(json, Json) ?? [];

    public static string ScopeLabel(string type, string value) => type switch
    {
        SkillTargets.Tenant => "công ty",
        SkillTargets.SubTenant => "công ty con",
        _ => $"phòng {DepartmentEnums.GetLabel(value) ?? value}",
    };

    public static (string Value, Error? Error) NormalizeTarget(string? type, string? value, bool allowUser)
    {
        type = type?.Trim() ?? "";
        value = value?.Trim() ?? "";
        var allowed = allowUser ? SkillTargets.Assignable : SkillTargets.Customizable;
        if (!allowed.Contains(type))
            return ("", Invalid($"Loại đích '{type}' không hợp lệ ({string.Join(", ", allowed.Order())})."));
        switch (type)
        {
            case SkillTargets.Tenant:
                return ("", null);
            case SkillTargets.SubTenant:
            case SkillTargets.User:
                return Guid.TryParse(value, out var id) ? (id.ToString(), null) : ("", Invalid($"Đích '{type}' phải là GUID."));
            default:
                return DepartmentEnums.Normalize(value) is { } code ? (code, null) : ("", Invalid($"Phòng ban '{value}' không hợp lệ."));
        }
    }

    public static SkillCustomizationDto ToDto(SkillCustomization c) => new()
    {
        Id = c.Id,
        SkillId = c.SkillId,
        ScopeType = c.ScopeType,
        ScopeValue = c.ScopeValue,
        ParameterValues = ReadValues(c.ParameterValuesJson),
        ExtraInstructions = c.ExtraInstructions,
        Status = c.Status,
        ReviewedBy = c.ReviewedBy,
        ReviewNote = c.ReviewNote,
        LastModified = c.LastModified ?? c.Created,
    };

    public static SkillAssignmentDto ToDto(SkillAssignment a) => new()
    {
        Id = a.Id, TargetType = a.TargetType, TargetValue = a.TargetValue, Enabled = a.Enabled, PinnedVersion = a.PinnedVersion,
    };

    public static List<SkillLayer> LayersFor(IEnumerable<SkillCustomization> approved, Guid? subTenantId, IReadOnlyCollection<string> departments)
    {
        var layers = new List<SkillLayer>();
        SkillLayer? Layer(string type, string value)
        {
            var c = approved.FirstOrDefault(x => x.ScopeType == type && x.ScopeValue == value && x.Status == CustomizationStatuses.Approved);
            return c is null ? null : new SkillLayer(ScopeLabel(type, value), ReadValues(c.ParameterValuesJson), c.ExtraInstructions);
        }

        if (Layer(SkillTargets.Tenant, "") is { } tenant)
            layers.Add(tenant);
        if (subTenantId is { } sub && Layer(SkillTargets.SubTenant, sub.ToString()) is { } subLayer)
            layers.Add(subLayer);
        foreach (var dept in departments.Order(StringComparer.Ordinal))
            if (Layer(SkillTargets.Department, dept) is { } deptLayer)
                layers.Add(deptLayer);
        return layers;
    }

    public static async Task<List<ResolvedSkill>> ResolveAsync(IApplicationUnitOfWork uow, Guid? userId, Guid? subTenantId,
        IReadOnlyCollection<string> departments, CancellationToken ct)
    {
        var user = userId?.ToString() ?? "";
        var sub = subTenantId?.ToString() ?? "";
        var applicable = await uow.Repository<SkillAssignment>().GetQueryable(x => !x.IsDeleted
                && (x.TargetType == SkillTargets.Tenant
                    || (x.TargetType == SkillTargets.SubTenant && x.TargetValue == sub)
                    || (x.TargetType == SkillTargets.Department && departments.Contains(x.TargetValue))
                    || (x.TargetType == SkillTargets.User && x.TargetValue == user)))
            .ToListAsync(ct);

        var chosen = applicable.GroupBy(a => a.SkillId)
            .Select(g => g.OrderByDescending(a => SkillTargets.Rank(a.TargetType)).First())
            .Where(a => a.Enabled)
            .ToDictionary(a => a.SkillId);
        if (chosen.Count == 0)
            return [];

        var ids = chosen.Keys.ToList();
        var skills = await uow.Repository<Skill>().GetQueryable(x => ids.Contains(x.Id) && !x.IsDeleted && x.Status == SkillStatuses.Published)
            .ToListAsync(ct);
        var skillIds = skills.Select(s => s.Id).ToList();

        var published = await uow.Repository<SkillVersion>()
            .GetQueryable(x => skillIds.Contains(x.SkillId) && x.Status == SkillStatuses.Published && !x.IsDeleted)
            .Select(x => new { x.Id, x.SkillId, x.Version })
            .ToListAsync(ct);
        var versionIds = new List<Guid>();
        foreach (var skill in skills)
        {
            var mine = published.Where(v => v.SkillId == skill.Id).ToList();
            var pick = chosen[skill.Id].PinnedVersion is { } pinned
                ? mine.FirstOrDefault(v => v.Version == pinned)
                : null;
            pick ??= mine.OrderByDescending(v => v.Version).FirstOrDefault();
            if (pick is not null)
                versionIds.Add(pick.Id);
        }
        var versions = (await uow.Repository<SkillVersion>().GetQueryable(x => versionIds.Contains(x.Id)).ToListAsync(ct))
            .ToDictionary(v => v.SkillId);

        var customizations = await uow.Repository<SkillCustomization>()
            .GetQueryable(x => skillIds.Contains(x.SkillId) && !x.IsDeleted && x.Status == CustomizationStatuses.Approved
                && (x.ScopeType == SkillTargets.Tenant
                    || (x.ScopeType == SkillTargets.SubTenant && x.ScopeValue == sub)
                    || (x.ScopeType == SkillTargets.Department && departments.Contains(x.ScopeValue))))
            .ToListAsync(ct);

        return skills.Where(s => versions.ContainsKey(s.Id)).OrderBy(s => s.Code, StringComparer.Ordinal)
            .Select(s => new ResolvedSkill(s, versions[s.Id], LayersFor(customizations.Where(c => c.SkillId == s.Id), subTenantId, departments)))
            .ToList();
    }

    public static RenderedSkill Render(ResolvedSkill r)
        => SkillRenderer.Render(r.Version.SkillMd, ReadFiles(r.Version.FilesJson), ReadParameters(r.Version.ParametersJson), r.Layers);

    public static (string Name, string Description) Meta(ResolvedSkill r)
    {
        var fm = SkillPackage.ParseFrontmatter(r.Version.SkillMd);
        return (SkillPackage.DisplayName(r.Version.SkillMd) ?? r.Skill.Name, fm.Description ?? r.Skill.Description ?? "");
    }

    public static MySkillContentDto ToContent(ResolvedSkill r, RenderedSkill rendered)
    {
        var (name, description) = Meta(r);
        return new MySkillContentDto
        {
            Code = r.Skill.Code,
            Name = name,
            Description = description,
            Version = r.Version.Version,
            Customized = r.Layers.Count > 0,
            SkillMd = rendered.SkillMd,
            Files = rendered.Files.Keys.Order(StringComparer.Ordinal).ToList(),
            MissingParameters = rendered.MissingParameters.ToList(),
        };
    }

    public static async Task<SkillDetailDto?> LoadDetailAsync(IApplicationUnitOfWork uow, Guid id, CancellationToken ct)
    {
        var skill = await uow.Repository<Skill>().GetQueryable(x => x.Id == id && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (skill is null)
            return null;
        var versions = await uow.Repository<SkillVersion>().GetQueryable(x => x.SkillId == id && !x.IsDeleted)
            .OrderByDescending(x => x.Version).ToListAsync(ct);
        var assignments = await uow.Repository<SkillAssignment>().GetQueryable(x => x.SkillId == id && !x.IsDeleted)
            .OrderBy(x => x.TargetType).ThenBy(x => x.TargetValue).ToListAsync(ct);
        var customizations = await uow.Repository<SkillCustomization>().GetQueryable(x => x.SkillId == id && !x.IsDeleted)
            .OrderBy(x => x.ScopeType).ThenBy(x => x.ScopeValue).ToListAsync(ct);

        var latest = versions.FirstOrDefault();
        return new SkillDetailDto
        {
            Id = skill.Id,
            Code = skill.Code,
            Name = skill.Name,
            Description = skill.Description,
            Status = skill.Status,
            LatestVersion = latest?.Version ?? 0,
            PublishedVersion = versions.Where(v => v.Status == SkillStatuses.Published).Select(v => (int?)v.Version).FirstOrDefault(),
            AssignmentCount = assignments.Count,
            PendingCustomizations = customizations.Count(c => c.Status == CustomizationStatuses.Pending),
            LastModified = skill.LastModified ?? skill.Created,
            Versions = versions.Select(v => new SkillVersionDto
            {
                Version = v.Version, Status = v.Status, Checksum = v.Checksum, Changelog = v.Changelog,
                FileCount = ReadFiles(v.FilesJson).Count + 1, PublishedAt = v.PublishedAt, Created = v.Created,
            }).ToList(),
            Parameters = latest is null ? [] : ReadParameters(latest.ParametersJson),
            Assignments = assignments.Select(ToDto).ToList(),
            Customizations = customizations.Select(ToDto).ToList(),
        };
    }
}

public sealed class ListSkillsHandler(IApplicationUnitOfWork uow) : IRequestHandler<ListSkillsQuery, BaseResult<List<SkillListItemDto>>>
{
    public async Task<BaseResult<List<SkillListItemDto>>> Handle(ListSkillsQuery request, CancellationToken ct)
    {
        var skills = await uow.Repository<Skill>().GetQueryable(x => !x.IsDeleted).OrderBy(x => x.Name).ToListAsync(ct);
        var ids = skills.Select(s => s.Id).ToList();
        var versions = await uow.Repository<SkillVersion>().GetQueryable(x => ids.Contains(x.SkillId) && !x.IsDeleted)
            .Select(x => new { x.SkillId, x.Version, x.Status }).ToListAsync(ct);
        var assignments = await uow.Repository<SkillAssignment>().GetQueryable(x => ids.Contains(x.SkillId) && !x.IsDeleted)
            .GroupBy(x => x.SkillId).Select(g => new { SkillId = g.Key, Count = g.Count() }).ToListAsync(ct);
        var pending = await uow.Repository<SkillCustomization>()
            .GetQueryable(x => ids.Contains(x.SkillId) && !x.IsDeleted && x.Status == CustomizationStatuses.Pending)
            .GroupBy(x => x.SkillId).Select(g => new { SkillId = g.Key, Count = g.Count() }).ToListAsync(ct);

        return BaseResult<List<SkillListItemDto>>.Ok(skills.Select(s => new SkillListItemDto
        {
            Id = s.Id,
            Code = s.Code,
            Name = s.Name,
            Description = s.Description,
            Status = s.Status,
            LatestVersion = versions.Where(v => v.SkillId == s.Id).Select(v => v.Version).DefaultIfEmpty(0).Max(),
            PublishedVersion = versions.Where(v => v.SkillId == s.Id && v.Status == SkillStatuses.Published).Select(v => (int?)v.Version).Max(),
            AssignmentCount = assignments.FirstOrDefault(a => a.SkillId == s.Id)?.Count ?? 0,
            PendingCustomizations = pending.FirstOrDefault(a => a.SkillId == s.Id)?.Count ?? 0,
            LastModified = s.LastModified ?? s.Created,
        }).ToList());
    }
}

public sealed class GetSkillHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetSkillQuery, BaseResult<SkillDetailDto>>
{
    public async Task<BaseResult<SkillDetailDto>> Handle(GetSkillQuery request, CancellationToken ct)
        => await SkillRules.LoadDetailAsync(uow, request.Id, ct) is { } detail
            ? BaseResult<SkillDetailDto>.Ok(detail)
            : BaseResult<SkillDetailDto>.Failure(SkillRules.NotFound());
}

public sealed class ImportSkillHandler(IApplicationUnitOfWork uow) : IRequestHandler<ImportSkillCommand, BaseResult<SkillImportResultDto>>
{
    public async Task<BaseResult<SkillImportResultDto>> Handle(ImportSkillCommand request, CancellationToken ct)
    {
        var parsedResult = request.Zip is not null
            ? SkillPackage.FromZip(request.Zip)
            : SkillPackage.FromFiles(request.Files ?? []);
        if (!parsedResult.Success)
            return BaseResult<SkillImportResultDto>.Failure(parsedResult.Errors.Select(e => SkillRules.Invalid(e)));
        var parsed = parsedResult.Skill!;

        var skills = uow.Repository<Skill>();
        var skill = await skills.GetQueryable(x => x.Code == parsed.Code && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (request.SkillId is { } expected && (skill is null || skill.Id != expected))
            return BaseResult<SkillImportResultDto>.Failure(SkillRules.Invalid(
                $"name trong SKILL.md ('{parsed.Code}') phải trùng mã của skill đang cập nhật."));

        var created = skill is null;
        if (skill is null)
        {
            skill = new Skill { Id = Guid.NewGuid(), Code = parsed.Code, Name = parsed.Name, Description = parsed.Description, Status = SkillStatuses.Draft };
            await skills.AddAsync(skill, ct);
        }

        var versionRepo = uow.Repository<SkillVersion>();
        var existing = await versionRepo.GetQueryable(x => x.SkillId == skill.Id && !x.IsDeleted, disableTracking: false)
            .OrderByDescending(x => x.Version).ToListAsync(ct);
        var allFiles = new Dictionary<string, string>(parsed.Files) { [SkillPackage.SkillFile] = parsed.SkillMd };
        var latest = existing.FirstOrDefault();
        if (latest is { Status: SkillStatuses.Published } && latest.Checksum == SkillPackage.ChecksumOf(allFiles))
            return BaseResult<SkillImportResultDto>.Failure(SkillRules.Invalid($"Nội dung giống hệt phiên bản {latest.Version} đã xuất bản."));

        var parametersJson = JsonSerializer.Serialize(parsed.Parameters, SkillRules.Json);
        var filesJson = JsonSerializer.Serialize(parsed.Files, SkillRules.Json);
        var replaced = latest is { Status: SkillStatuses.Draft };
        SkillVersion version;
        if (replaced)
        {
            version = latest!;
            version.SkillMd = parsed.SkillMd;
            version.FilesJson = filesJson;
            version.ParametersJson = parametersJson;
            version.Checksum = parsed.Checksum;
            version.Changelog = request.Changelog?.Trim();
            await versionRepo.UpdateAsync(version, ct);
        }
        else
        {
            version = new SkillVersion
            {
                Id = Guid.NewGuid(),
                SkillId = skill.Id,
                Version = (latest?.Version ?? 0) + 1,
                Status = SkillStatuses.Draft,
                SkillMd = parsed.SkillMd,
                FilesJson = filesJson,
                ParametersJson = parametersJson,
                Checksum = parsed.Checksum,
                Changelog = request.Changelog?.Trim(),
            };
            await versionRepo.AddAsync(version, ct);
        }

        skill.Name = parsed.Name;
        skill.Description = parsed.Description;
        if (!created)
            await skills.UpdateAsync(skill, ct);
        await uow.SaveChangesAsync();

        return BaseResult<SkillImportResultDto>.Ok(new SkillImportResultDto
        {
            Skill = (await SkillRules.LoadDetailAsync(uow, skill.Id, ct))!,
            Version = version.Version,
            CreatedSkill = created,
            ReplacedDraft = replaced,
            Warnings = parsed.Warnings.ToList(),
        });
    }
}

public sealed class GetSkillVersionHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetSkillVersionQuery, BaseResult<SkillVersionContentDto>>
{
    public async Task<BaseResult<SkillVersionContentDto>> Handle(GetSkillVersionQuery request, CancellationToken ct)
    {
        var v = await uow.Repository<SkillVersion>()
            .GetQueryable(x => x.SkillId == request.SkillId && x.Version == request.Version && !x.IsDeleted).FirstOrDefaultAsync(ct);
        return v is null
            ? BaseResult<SkillVersionContentDto>.Failure(SkillRules.NotFound())
            : BaseResult<SkillVersionContentDto>.Ok(new SkillVersionContentDto
            {
                Version = v.Version,
                Status = v.Status,
                SkillMd = v.SkillMd,
                Files = SkillRules.ReadFiles(v.FilesJson),
                Parameters = SkillRules.ReadParameters(v.ParametersJson),
            });
    }
}

public sealed class DiffSkillVersionsHandler(IApplicationUnitOfWork uow) : IRequestHandler<DiffSkillVersionsQuery, BaseResult<SkillDiffDto>>
{
    public async Task<BaseResult<SkillDiffDto>> Handle(DiffSkillVersionsQuery request, CancellationToken ct)
    {
        var versions = await uow.Repository<SkillVersion>()
            .GetQueryable(x => x.SkillId == request.SkillId && !x.IsDeleted && (x.Version == request.From || x.Version == request.To))
            .ToListAsync(ct);
        var from = versions.FirstOrDefault(v => v.Version == request.From);
        var to = versions.FirstOrDefault(v => v.Version == request.To);
        if (from is null || to is null)
            return BaseResult<SkillDiffDto>.Failure(SkillRules.NotFound());

        IReadOnlyDictionary<string, string> Everything(SkillVersion v)
            => new Dictionary<string, string>(SkillRules.ReadFiles(v.FilesJson)) { [SkillPackage.SkillFile] = v.SkillMd };
        var diff = SkillPackage.Diff(Everything(from), Everything(to));
        return BaseResult<SkillDiffDto>.Ok(new SkillDiffDto
        {
            From = request.From, To = request.To,
            Added = diff.Added.ToList(), Removed = diff.Removed.ToList(), Modified = diff.Modified.ToList(),
        });
    }
}

public sealed class PublishSkillVersionHandler(IApplicationUnitOfWork uow) : IRequestHandler<PublishSkillVersionCommand, BaseResult<SkillDetailDto>>
{
    public async Task<BaseResult<SkillDetailDto>> Handle(PublishSkillVersionCommand request, CancellationToken ct)
    {
        var skill = await uow.Repository<Skill>().GetQueryable(x => x.Id == request.SkillId && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (skill is null)
            return BaseResult<SkillDetailDto>.Failure(SkillRules.NotFound());
        var versions = uow.Repository<SkillVersion>();
        var version = await versions.GetQueryable(x => x.SkillId == skill.Id && x.Version == request.Version && !x.IsDeleted, disableTracking: false)
            .FirstOrDefaultAsync(ct);
        if (version is null)
            return BaseResult<SkillDetailDto>.Failure(SkillRules.NotFound());
        if (version.Status == SkillStatuses.Published)
            return BaseResult<SkillDetailDto>.Failure(SkillRules.Invalid($"Phiên bản {version.Version} đã được xuất bản."));
        if (!await SkillRules.HasEnabledAssignmentAsync(uow, skill.Id, ct))
            return BaseResult<SkillDetailDto>.Failure(SkillRules.Invalid(SkillRules.AssignBeforePublishMessage));

        version.Status = SkillStatuses.Published;
        version.PublishedAt = DateTimeOffset.UtcNow;
        await versions.UpdateAsync(version, ct);
        if (skill.Status == SkillStatuses.Draft)
        {
            skill.Status = SkillStatuses.Published;
            await uow.Repository<Skill>().UpdateAsync(skill, ct);
        }
        await uow.SaveChangesAsync();
        return BaseResult<SkillDetailDto>.Ok((await SkillRules.LoadDetailAsync(uow, skill.Id, ct))!);
    }
}

public sealed class SetSkillStatusHandler(IApplicationUnitOfWork uow) : IRequestHandler<SetSkillStatusCommand, BaseResult<SkillDetailDto>>
{
    public async Task<BaseResult<SkillDetailDto>> Handle(SetSkillStatusCommand request, CancellationToken ct)
    {
        if (request.Status is not (SkillStatuses.Published or SkillStatuses.Archived))
            return BaseResult<SkillDetailDto>.Failure(SkillRules.Invalid("Trạng thái chỉ nhận published hoặc archived."));
        var skills = uow.Repository<Skill>();
        var skill = await skills.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (skill is null)
            return BaseResult<SkillDetailDto>.Failure(SkillRules.NotFound());
        if (request.Status == SkillStatuses.Published
            && !await uow.Repository<SkillVersion>().GetQueryable(x => x.SkillId == skill.Id && x.Status == SkillStatuses.Published && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<SkillDetailDto>.Failure(SkillRules.Invalid("Cần xuất bản ít nhất một phiên bản trước khi bật skill."));
        if (request.Status == SkillStatuses.Published && !await SkillRules.HasEnabledAssignmentAsync(uow, skill.Id, ct))
            return BaseResult<SkillDetailDto>.Failure(SkillRules.Invalid(SkillRules.AssignBeforePublishMessage));

        skill.Status = request.Status;
        await skills.UpdateAsync(skill, ct);
        await uow.SaveChangesAsync();
        return BaseResult<SkillDetailDto>.Ok((await SkillRules.LoadDetailAsync(uow, skill.Id, ct))!);
    }
}

public sealed class SaveSkillAssignmentsHandler(IApplicationUnitOfWork uow)
    : IRequestHandler<SaveSkillAssignmentsCommand, BaseResult<List<SkillAssignmentDto>>>
{
    public async Task<BaseResult<List<SkillAssignmentDto>>> Handle(SaveSkillAssignmentsCommand request, CancellationToken ct)
    {
        var skill = await uow.Repository<Skill>().GetQueryable(x => x.Id == request.SkillId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (skill is null)
            return BaseResult<List<SkillAssignmentDto>>.Failure(SkillRules.NotFound());
        if (skill.Status == SkillStatuses.Published && !request.Assignments.Any(a => a.Enabled))
            return BaseResult<List<SkillAssignmentDto>>.Failure(SkillRules.Invalid(
                "Skill đang bật phải còn ít nhất một đối tượng được gán (đang bật). Muốn gỡ hết, hãy tắt skill trước."));

        var publishedVersions = await uow.Repository<SkillVersion>()
            .GetQueryable(x => x.SkillId == request.SkillId && x.Status == SkillStatuses.Published && !x.IsDeleted)
            .Select(x => x.Version).ToListAsync(ct);

        var wanted = new Dictionary<(string, string), SkillAssignmentDto>();
        foreach (var a in request.Assignments)
        {
            var (value, error) = SkillRules.NormalizeTarget(a.TargetType, a.TargetValue, allowUser: true);
            if (error is not null)
                return BaseResult<List<SkillAssignmentDto>>.Failure(error);
            if (a.PinnedVersion is { } pin && !publishedVersions.Contains(pin))
                return BaseResult<List<SkillAssignmentDto>>.Failure(SkillRules.Invalid($"Phiên bản ghim {pin} chưa được xuất bản."));
            if (!wanted.TryAdd((a.TargetType.Trim(), value), a with { TargetType = a.TargetType.Trim(), TargetValue = value }))
                return BaseResult<List<SkillAssignmentDto>>.Failure(SkillRules.Invalid($"Đích '{a.TargetType}' '{value}' bị trùng."));
        }

        var repo = uow.Repository<SkillAssignment>();
        var existing = await repo.GetQueryable(x => x.SkillId == request.SkillId && !x.IsDeleted, disableTracking: false).ToListAsync(ct);
        var removed = existing.Where(e => !wanted.ContainsKey((e.TargetType, e.TargetValue))).ToList();
        if (removed.Count > 0)
            await repo.DeleteRangeAsync(removed, ct);

        foreach (var (key, dto) in wanted)
        {
            var current = existing.FirstOrDefault(e => (e.TargetType, e.TargetValue) == key);
            if (current is null)
                await repo.AddAsync(new SkillAssignment
                {
                    Id = Guid.NewGuid(), SkillId = request.SkillId, TargetType = key.Item1, TargetValue = key.Item2,
                    Enabled = dto.Enabled, PinnedVersion = dto.PinnedVersion,
                }, ct);
            else
            {
                current.Enabled = dto.Enabled;
                current.PinnedVersion = dto.PinnedVersion;
                await repo.UpdateAsync(current, ct);
            }
        }
        await uow.SaveChangesAsync();

        var saved = await repo.GetQueryable(x => x.SkillId == request.SkillId && !x.IsDeleted)
            .OrderBy(x => x.TargetType).ThenBy(x => x.TargetValue).ToListAsync(ct);
        return BaseResult<List<SkillAssignmentDto>>.Ok(saved.Select(SkillRules.ToDto).ToList());
    }
}

public sealed class ReviewSkillCustomizationHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<ReviewSkillCustomizationCommand, BaseResult<SkillCustomizationDto>>
{
    public async Task<BaseResult<SkillCustomizationDto>> Handle(ReviewSkillCustomizationCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<SkillCustomization>();
        var c = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (c is null)
            return BaseResult<SkillCustomizationDto>.Failure(SkillRules.NotFound());
        if (!request.Approve && string.IsNullOrWhiteSpace(request.Note))
            return BaseResult<SkillCustomizationDto>.Failure(SkillRules.Invalid("Cần ghi lý do khi từ chối.", "note"));

        c.Status = request.Approve ? CustomizationStatuses.Approved : CustomizationStatuses.Rejected;
        c.ReviewedBy = user.UserName;
        c.ReviewedAt = DateTimeOffset.UtcNow;
        c.ReviewNote = request.Note?.Trim();
        await repo.UpdateAsync(c, ct);
        await uow.SaveChangesAsync();
        return BaseResult<SkillCustomizationDto>.Ok(SkillRules.ToDto(c));
    }
}

public sealed class DeleteSkillHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user) : IRequestHandler<DeleteSkillCommand, BaseResult>
{
    public async Task<BaseResult> Handle(DeleteSkillCommand request, CancellationToken ct)
    {
        var skill = await uow.Repository<Skill>().GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false)
            .FirstOrDefaultAsync(ct);
        if (skill is null)
            return BaseResult.Failure(SkillRules.NotFound());
        if (skill.Status == SkillStatuses.Published)
            return BaseResult.Failure(SkillRules.Invalid("Skill đang bật. Hãy tắt skill trước khi xoá."));

        var by = string.IsNullOrWhiteSpace(user.UserName) ? "system" : user.UserName;
        var versions = await uow.Repository<SkillVersion>().GetQueryable(x => x.SkillId == skill.Id && !x.IsDeleted, disableTracking: false).ToListAsync(ct);
        var assignments = await uow.Repository<SkillAssignment>().GetQueryable(x => x.SkillId == skill.Id && !x.IsDeleted, disableTracking: false).ToListAsync(ct);
        var customizations = await uow.Repository<SkillCustomization>().GetQueryable(x => x.SkillId == skill.Id && !x.IsDeleted, disableTracking: false).ToListAsync(ct);

        if (versions.Count > 0)
            await uow.Repository<SkillVersion>().SoftDeleteRangeAsync(versions, by, ct);
        if (assignments.Count > 0)
            await uow.Repository<SkillAssignment>().SoftDeleteRangeAsync(assignments, by, ct);
        if (customizations.Count > 0)
            await uow.Repository<SkillCustomization>().SoftDeleteRangeAsync(customizations, by, ct);
        await uow.Repository<Skill>().SoftDeleteAsync(skill, by, ct);
        await uow.SaveChangesAsync();
        return BaseResult.Ok();
    }
}

public sealed class DeleteSkillCustomizationHandler(IApplicationUnitOfWork uow) : IRequestHandler<DeleteSkillCustomizationCommand, BaseResult>
{
    public async Task<BaseResult> Handle(DeleteSkillCustomizationCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<SkillCustomization>();
        var c = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (c is null)
            return BaseResult.Failure(SkillRules.NotFound());
        await repo.DeleteRangeAsync([c], ct);
        await uow.SaveChangesAsync();
        return BaseResult.Ok();
    }
}

public sealed class PreviewSkillHandler(IApplicationUnitOfWork uow) : IRequestHandler<PreviewSkillQuery, BaseResult<MySkillContentDto>>
{
    public async Task<BaseResult<MySkillContentDto>> Handle(PreviewSkillQuery request, CancellationToken ct)
    {
        var skill = await uow.Repository<Skill>().GetQueryable(x => x.Id == request.SkillId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (skill is null)
            return BaseResult<MySkillContentDto>.Failure(SkillRules.NotFound());

        var departments = new List<string>();
        foreach (var d in request.DepartmentCodes)
        {
            if (DepartmentEnums.Normalize(d) is not { } code)
                return BaseResult<MySkillContentDto>.Failure(SkillRules.Invalid($"Phòng ban '{d}' không hợp lệ."));
            departments.Add(code);
        }

        var version = await uow.Repository<SkillVersion>().GetQueryable(x => x.SkillId == skill.Id && !x.IsDeleted)
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
        if (version is null)
            return BaseResult<MySkillContentDto>.Failure(SkillRules.Invalid("Skill chưa có phiên bản nào."));
        var approved = await uow.Repository<SkillCustomization>()
            .GetQueryable(x => x.SkillId == skill.Id && !x.IsDeleted && x.Status == CustomizationStatuses.Approved).ToListAsync(ct);

        var resolved = new ResolvedSkill(skill, version, SkillRules.LayersFor(approved, request.SubTenantId, departments));
        return BaseResult<MySkillContentDto>.Ok(SkillRules.ToContent(resolved, SkillRules.Render(resolved)));
    }
}

public sealed class UpsertSkillCustomizationHandler(IUserService userService, IAuthenticatedUserService authenticatedUser,
    IApplicationUnitOfWork uow) : IRequestHandler<UpsertSkillCustomizationCommand, BaseResult<SkillCustomizationDto>>
{
    public async Task<BaseResult<SkillCustomizationDto>> Handle(UpsertSkillCustomizationCommand request, CancellationToken ct)
    {
        var (scopeValue, error) = SkillRules.NormalizeTarget(request.ScopeType, request.ScopeValue, allowUser: false);
        if (error is not null)
            return BaseResult<SkillCustomizationDto>.Failure(error);
        var scopeType = request.ScopeType.Trim();

        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var me = await userService.GetCurrentUserAsync();
        var role = me.Success ? me.Data.Role : "";
        string status;
        if (scope.IsTenantAdmin)
            status = CustomizationStatuses.Approved;
        else if (scopeType == SkillTargets.SubTenant && role == "SubTenantAdmin" && scope.SubTenantId?.ToString() == scopeValue)
            status = CustomizationStatuses.Approved;
        else if (scopeType == SkillTargets.Department && role == "DepartmentManager" && scope.DepartmentCodes.Contains(scopeValue))
            status = CustomizationStatuses.Pending;
        else
            return BaseResult<SkillCustomizationDto>.Failure(SkillRules.Denied("Bạn không có quyền tuỳ biến skill cho phạm vi này."));

        var skill = await uow.Repository<Skill>().GetQueryable(x => x.Id == request.SkillId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (skill is null)
            return BaseResult<SkillCustomizationDto>.Failure(SkillRules.NotFound());

        var latest = await uow.Repository<SkillVersion>().GetQueryable(x => x.SkillId == skill.Id && !x.IsDeleted)
            .OrderByDescending(x => x.Version).Select(x => x.ParametersJson).FirstOrDefaultAsync(ct);
        var declared = SkillRules.ReadParameters(latest ?? "[]").ToDictionary(p => p.Key);
        foreach (var (key, value) in request.ParameterValues)
        {
            if (!declared.TryGetValue(key, out var parameter))
                return BaseResult<SkillCustomizationDto>.Failure(SkillRules.Invalid($"Tham số '{key}' chưa được skill khai báo.", "parameterValues"));
            if (SkillRenderer.ValidateValue(parameter, value) is { } problem)
                return BaseResult<SkillCustomizationDto>.Failure(SkillRules.Invalid(problem, "parameterValues"));
        }
        var extra = request.ExtraInstructions?.Trim();
        if (extra is { Length: > SkillRenderer.MaxExtraInstructionsLength })
            return BaseResult<SkillCustomizationDto>.Failure(SkillRules.Invalid(
                $"Hướng dẫn bổ sung tối đa {SkillRenderer.MaxExtraInstructionsLength} ký tự.", "extraInstructions"));
        if (extra is not null && SkillPackage.FindSecret(extra) is { } secret)
            return BaseResult<SkillCustomizationDto>.Failure(SkillRules.Invalid($"Hướng dẫn bổ sung có vẻ chứa thông tin bí mật ({secret}).", "extraInstructions"));

        var repo = uow.Repository<SkillCustomization>();
        var current = await repo.GetQueryable(x => x.SkillId == skill.Id && x.ScopeType == scopeType && x.ScopeValue == scopeValue && !x.IsDeleted,
            disableTracking: false).FirstOrDefaultAsync(ct);
        var values = JsonSerializer.Serialize(request.ParameterValues, SkillRules.Json);
        if (current is null)
        {
            current = new SkillCustomization
            {
                Id = Guid.NewGuid(), SkillId = skill.Id, ScopeType = scopeType, ScopeValue = scopeValue,
                ParameterValuesJson = values, ExtraInstructions = extra, Status = status,
            };
            await repo.AddAsync(current, ct);
        }
        else
        {
            current.ParameterValuesJson = values;
            current.ExtraInstructions = extra;
            current.Status = status;
            current.ReviewedBy = null;
            current.ReviewedAt = null;
            current.ReviewNote = null;
            await repo.UpdateAsync(current, ct);
        }
        if (status == CustomizationStatuses.Approved)
        {
            current.ReviewedBy = authenticatedUser.UserName;
            current.ReviewedAt = DateTimeOffset.UtcNow;
        }
        await uow.SaveChangesAsync();
        return BaseResult<SkillCustomizationDto>.Ok(SkillRules.ToDto(current));
    }
}

public sealed class ListMySkillsHandler(IUserService userService, IAuthenticatedUserService authenticatedUser, IApplicationUnitOfWork uow)
    : IRequestHandler<ListMySkillsQuery, BaseResult<List<MySkillDto>>>
{
    public async Task<BaseResult<List<MySkillDto>>> Handle(ListMySkillsQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        if (scope.UserId is null)
            return BaseResult<List<MySkillDto>>.Failure(new Error(ErrorCode.UserNotFound, "Tài khoản chưa có hồ sơ người dùng trong tenant này."));

        var resolved = await SkillRules.ResolveAsync(uow, scope.UserId, scope.SubTenantId, scope.DepartmentCodes, ct);
        return BaseResult<List<MySkillDto>>.Ok(resolved.Select(r =>
        {
            var (name, description) = SkillRules.Meta(r);
            return new MySkillDto { Code = r.Skill.Code, Name = name, Description = description, Version = r.Version.Version, Customized = r.Layers.Count > 0 };
        }).ToList());
    }
}

internal static class MySkillLookup
{
    public static async Task<(ViewerScope? Scope, ResolvedSkill? Skill)> FindAsync(IUserService userService,
        IAuthenticatedUserService authenticatedUser, IApplicationUnitOfWork uow, string code, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        if (scope.UserId is null)
            return (null, null);
        var resolved = await SkillRules.ResolveAsync(uow, scope.UserId, scope.SubTenantId, scope.DepartmentCodes, ct);
        return (scope, resolved.FirstOrDefault(r => r.Skill.Code == code));
    }

    public static async Task LogAsync(IApplicationUnitOfWork uow, ResolvedSkill skill, Guid? userId, string channel)
    {
        await uow.Repository<SkillUsageLog>().AddAsync(new SkillUsageLog
        {
            Id = Guid.NewGuid(), SkillId = skill.Skill.Id, VersionNumber = skill.Version.Version, UserId = userId,
            Channel = channel, UsedAt = DateTimeOffset.UtcNow,
        });
        await uow.SaveChangesAsync();
    }
}

public sealed class GetMySkillHandler(IUserService userService, IAuthenticatedUserService authenticatedUser, IApplicationUnitOfWork uow)
    : IRequestHandler<GetMySkillQuery, BaseResult<MySkillContentDto>>
{
    private static readonly IReadOnlySet<string> Channels = new HashSet<string> { "mcp", "web" };

    public async Task<BaseResult<MySkillContentDto>> Handle(GetMySkillQuery request, CancellationToken ct)
    {
        var (scope, skill) = await MySkillLookup.FindAsync(userService, authenticatedUser, uow, request.Code, ct);
        if (skill is null)
            return BaseResult<MySkillContentDto>.Failure(SkillRules.NoSkill());

        await MySkillLookup.LogAsync(uow, skill, scope!.UserId, Channels.Contains(request.Channel) ? request.Channel : "mcp");
        return BaseResult<MySkillContentDto>.Ok(SkillRules.ToContent(skill, SkillRules.Render(skill)));
    }
}

public sealed class GetMySkillFileHandler(IUserService userService, IAuthenticatedUserService authenticatedUser, IApplicationUnitOfWork uow)
    : IRequestHandler<GetMySkillFileQuery, BaseResult<MySkillFileDto>>
{
    public async Task<BaseResult<MySkillFileDto>> Handle(GetMySkillFileQuery request, CancellationToken ct)
    {
        var (_, skill) = await MySkillLookup.FindAsync(userService, authenticatedUser, uow, request.Code, ct);
        if (skill is null)
            return BaseResult<MySkillFileDto>.Failure(SkillRules.NoSkill());
        if (!SkillPackage.IsSafePath(request.Path, out var path))
            return BaseResult<MySkillFileDto>.Failure(SkillRules.Invalid("Đường dẫn file không hợp lệ."));

        var rendered = SkillRules.Render(skill);
        if (path == SkillPackage.SkillFile)
            return BaseResult<MySkillFileDto>.Ok(new MySkillFileDto(path, rendered.SkillMd));
        return rendered.Files.TryGetValue(path, out var content)
            ? BaseResult<MySkillFileDto>.Ok(new MySkillFileDto(path, content))
            : BaseResult<MySkillFileDto>.Failure(new Error(ErrorCode.NotFound, $"Skill không có file '{path}'."));
    }
}

public sealed class ExportMySkillHandler(IUserService userService, IAuthenticatedUserService authenticatedUser, IApplicationUnitOfWork uow)
    : IRequestHandler<ExportMySkillQuery, BaseResult<SkillExportDto>>
{
    public async Task<BaseResult<SkillExportDto>> Handle(ExportMySkillQuery request, CancellationToken ct)
    {
        var (scope, skill) = await MySkillLookup.FindAsync(userService, authenticatedUser, uow, request.Code, ct);
        if (skill is null)
            return BaseResult<SkillExportDto>.Failure(SkillRules.NoSkill());

        var rendered = SkillRules.Render(skill);
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string path, string content)
            {
                using var stream = zip.CreateEntry($"{skill.Skill.Code}/{path}", CompressionLevel.Optimal).Open();
                stream.Write(new UTF8Encoding(false).GetBytes(content));
            }
            Add(SkillPackage.SkillFile, rendered.SkillMd);
            foreach (var (path, content) in rendered.Files)
                Add(path, content);
        }

        await MySkillLookup.LogAsync(uow, skill, scope!.UserId, "export");
        return BaseResult<SkillExportDto>.Ok(new SkillExportDto($"{skill.Skill.Code}.zip", ms.ToArray()));
    }
}
