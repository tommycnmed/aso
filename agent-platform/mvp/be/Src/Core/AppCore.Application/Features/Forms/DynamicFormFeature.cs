using AppCore.Application.DTOs;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Constants;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.DashboardStudio;
using AppCore.Domain.Entities.DataStudio;
using AppCore.Domain.Entities.Forms;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Forms;

public record FormListItemDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string Status { get; init; } = null!;
    public int? PublishedVersion { get; init; }
    public bool HasUnpublishedChanges { get; init; }
    public int FieldCount { get; init; }
    public int SubmissionCount { get; init; }
    public Guid? DatasetId { get; init; }
    public DateTimeOffset Created { get; init; }
    public DateTimeOffset? LastModified { get; init; }
}

public sealed record FormDetailDto : FormListItemDto
{
    public FormDefinition Definition { get; init; } = new();
    public FormSettings Settings { get; init; } = new();
    public List<string> Issues { get; init; } = [];
    public List<string> PublishedKeys { get; init; } = [];
}

public sealed record FormSubmissionDto
{
    public string RecordId { get; init; } = null!;
    public DateTimeOffset ReceivedAt { get; init; }
    public string? SubmittedBy { get; init; }
    public string? SubmittedByName { get; init; }
    public string? DepartmentCode { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public int Revision { get; init; }
    public Dictionary<string, JsonElement> Values { get; init; } = [];
}

public sealed record GetFormsQuery : IRequest<PagedResponse<FormListItemDto>>
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public string? Search { get; init; }
    public string? Status { get; init; }
}

public sealed record GetFormQuery(Guid Id) : IRequest<BaseResult<FormDetailDto>>;

public sealed record CreateFormCommand : IRequest<BaseResult<FormDetailDto>>
{
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public FormDefinition? Definition { get; init; }
    public FormSettings? Settings { get; init; }
}

public sealed record UpdateFormDraftCommand : IRequest<BaseResult<FormDetailDto>>
{
    public Guid Id { get; set; }
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public FormDefinition Definition { get; init; } = new();
    public FormSettings Settings { get; init; } = new();
}

public sealed record PublishFormCommand(Guid Id) : IRequest<BaseResult<FormDetailDto>>;

public sealed record ChangeFormStatusCommand : IRequest<BaseResult<FormDetailDto>>
{
    public Guid Id { get; set; }
    public string Status { get; init; } = null!;
}

public sealed record DeleteFormCommand(Guid Id) : IRequest<BaseResult>;

public sealed record GetFormSubmissionsQuery : IRequest<PagedResponse<FormSubmissionDto>>
{
    public Guid Id { get; set; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 50;
}

public sealed class GetFormsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetFormsQuery, PagedResponse<FormListItemDto>>
{
    public async Task<PagedResponse<FormListItemDto>> Handle(GetFormsQuery request, CancellationToken ct)
    {
        var query = uow.Repository<DynamicForm>().GetQueryable(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(x => x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(x => x.Status == request.Status);

        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var pageNumber = Math.Max(request.PageNumber, 1);
        var total = await query.CountAsync(ct);
        var forms = await query.OrderByDescending(x => x.LastModified ?? x.Created).Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var items = await FormMapper.ToListItemsAsync(uow, forms, ct);
        return PagedResponse<FormListItemDto>.Ok(new PaginationResponseDto<FormListItemDto>(items, total, pageNumber, pageSize));
    }
}

public sealed class GetFormHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetFormQuery, BaseResult<FormDetailDto>>
{
    public async Task<BaseResult<FormDetailDto>> Handle(GetFormQuery request, CancellationToken ct)
    {
        var form = await FormMapper.FindAsync(uow, request.Id, tracking: false, ct);
        return form is null ? BaseResult<FormDetailDto>.Failure(FormMapper.NotFound()) : BaseResult<FormDetailDto>.Ok(await FormMapper.ToDetailAsync(uow, form, ct));
    }
}

public sealed class CreateFormHandler(IApplicationUnitOfWork uow) : IRequestHandler<CreateFormCommand, BaseResult<FormDetailDto>>
{
    public async Task<BaseResult<FormDetailDto>> Handle(CreateFormCommand request, CancellationToken ct)
    {
        var code = request.Code?.Trim() ?? "";
        if (!FormRules.CodePattern().IsMatch(code))
            return BaseResult<FormDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Mã form gồm chữ thường, số, gạch ngang/gạch dưới, bắt đầu bằng chữ (tối đa 100 ký tự).", "code"));
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
            return BaseResult<FormDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Tên form bắt buộc, tối đa 200 ký tự.", "name"));
        var repo = uow.Repository<DynamicForm>();
        if (await repo.GetQueryable(x => x.Code == code && !x.IsDeleted).AnyAsync(ct))
            return BaseResult<FormDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Mã form '{code}' đã được dùng.", "code"));

        var form = new DynamicForm
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = request.Name.Trim(),
            Description = request.Description,
            DraftSchemaJson = (request.Definition ?? new FormDefinition()).ToJson(),
            SettingsJson = JsonSerializer.Serialize(request.Settings ?? new FormSettings(), FormDefinition.JsonOptions),
        };
        await repo.AddAsync(form, ct);
        await uow.SaveChangesAsync();
        return BaseResult<FormDetailDto>.Ok(await FormMapper.ToDetailAsync(uow, form, ct));
    }
}

public sealed class UpdateFormDraftHandler(IApplicationUnitOfWork uow) : IRequestHandler<UpdateFormDraftCommand, BaseResult<FormDetailDto>>
{
    public async Task<BaseResult<FormDetailDto>> Handle(UpdateFormDraftCommand request, CancellationToken ct)
    {
        var form = await FormMapper.FindAsync(uow, request.Id, tracking: true, ct);
        if (form is null)
            return BaseResult<FormDetailDto>.Failure(FormMapper.NotFound());
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
            return BaseResult<FormDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Tên form bắt buộc, tối đa 200 ký tự.", "name"));
        if (FormSettingsRules.Check(request.Settings) is { } settingsError)
            return BaseResult<FormDetailDto>.Failure(settingsError);

        form.Name = request.Name.Trim();
        form.Description = request.Description;
        form.DraftSchemaJson = request.Definition.ToJson();
        form.SettingsJson = JsonSerializer.Serialize(FormSettingsRules.Normalize(request.Settings), FormDefinition.JsonOptions);
        await uow.Repository<DynamicForm>().UpdateAsync(form, ct);
        await uow.SaveChangesAsync();
        return BaseResult<FormDetailDto>.Ok(await FormMapper.ToDetailAsync(uow, form, ct));
    }
}

public sealed class PublishFormHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user)
    : IRequestHandler<PublishFormCommand, BaseResult<FormDetailDto>>
{
    public async Task<BaseResult<FormDetailDto>> Handle(PublishFormCommand request, CancellationToken ct)
    {
        var form = await FormMapper.FindAsync(uow, request.Id, tracking: true, ct);
        if (form is null)
            return BaseResult<FormDetailDto>.Failure(FormMapper.NotFound());
        var definition = FormDefinition.Parse(form.DraftSchemaJson);
        var issues = FormRules.Validate(definition);
        var previous = await FormMapper.PublishedDefinitionAsync(uow, form, ct);
        if (previous is not null)
            issues.AddRange(FormRules.CheckCompatibility(previous, definition));
        if (issues.Count > 0)
            return BaseResult<FormDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, string.Join(" ", issues.Take(10)), "definition"));

        await using var transaction = await uow.BeginTransactionAsync();
        var dataset = await FormDatasets.EnsureAsync(uow, form, ct);
        await FormDatasets.SyncFieldsAsync(uow, dataset, definition, ct);

        var version = (form.PublishedVersion ?? 0) + 1;
        await uow.Repository<DynamicFormVersion>().AddAsync(new DynamicFormVersion
        {
            Id = Guid.NewGuid(),
            FormId = form.Id,
            Version = version,
            SchemaJson = definition.ToJson(),
            JsonSchemaJson = FormRules.BuildJsonSchema(definition).ToJsonString(),
            PublishedAt = DateTimeOffset.UtcNow,
            PublishedBy = Guid.TryParse(user.UserId, out var by) ? by : null,
        }, ct);
        form.PublishedVersion = version;
        form.DatasetId = dataset.Id;
        if (form.Status == "draft")
            form.Status = "published";
        await uow.Repository<DynamicForm>().UpdateAsync(form, ct);
        await uow.SaveChangesAsync();
        await transaction.CommitAsync(ct);
        return BaseResult<FormDetailDto>.Ok(await FormMapper.ToDetailAsync(uow, form, ct));
    }
}

public sealed class ChangeFormStatusHandler(IApplicationUnitOfWork uow) : IRequestHandler<ChangeFormStatusCommand, BaseResult<FormDetailDto>>
{
    public async Task<BaseResult<FormDetailDto>> Handle(ChangeFormStatusCommand request, CancellationToken ct)
    {
        var form = await FormMapper.FindAsync(uow, request.Id, tracking: true, ct);
        if (form is null)
            return BaseResult<FormDetailDto>.Failure(FormMapper.NotFound());
        if (request.Status is not ("published" or "closed"))
            return BaseResult<FormDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Trạng thái chỉ nhận published (mở nhận) hoặc closed (đóng).", "status"));
        if (form.PublishedVersion is null)
            return BaseResult<FormDetailDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Form chưa xuất bản — hãy xuất bản trước.", "status"));
        form.Status = request.Status;
        await uow.Repository<DynamicForm>().UpdateAsync(form, ct);
        await uow.SaveChangesAsync();
        return BaseResult<FormDetailDto>.Ok(await FormMapper.ToDetailAsync(uow, form, ct));
    }
}

public sealed class DeleteFormHandler(IApplicationUnitOfWork uow, IAuthenticatedUserService user) : IRequestHandler<DeleteFormCommand, BaseResult>
{
    public async Task<BaseResult> Handle(DeleteFormCommand request, CancellationToken ct)
    {
        var form = await FormMapper.FindAsync(uow, request.Id, tracking: true, ct);
        if (form is null)
            return BaseResult.Failure(FormMapper.NotFound());
        if (await uow.Repository<MenuNode>().GetQueryable(x => x.FormId == form.Id && !x.IsDeleted).AnyAsync(ct))
            return BaseResult.Failure(new Error(ErrorCode.FieldDataInvalid, "Form đang nằm trong menu ứng dụng — gỡ khỏi menu trước khi xoá."));
        await uow.Repository<DynamicForm>().SoftDeleteAsync(form, user.UserName ?? user.UserId, ct);
        await uow.SaveChangesAsync();
        return BaseResult.Ok();
    }
}

public sealed class GetFormSubmissionsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetFormSubmissionsQuery, PagedResponse<FormSubmissionDto>>
{
    public async Task<PagedResponse<FormSubmissionDto>> Handle(GetFormSubmissionsQuery request, CancellationToken ct)
    {
        var form = await FormMapper.FindAsync(uow, request.Id, tracking: false, ct);
        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var pageNumber = Math.Max(request.PageNumber, 1);
        if (form?.DatasetId is not { } datasetId)
            return PagedResponse<FormSubmissionDto>.Ok(new PaginationResponseDto<FormSubmissionDto>([], 0, pageNumber, pageSize));

        var query = uow.Repository<RawIngestRecord>().GetQueryable(x => x.DatasetId == datasetId && x.BatchId == null && !x.IsDeleted);
        var total = await query.CountAsync(ct);
        var records = await query.OrderByDescending(x => x.ReceivedAt).Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return PagedResponse<FormSubmissionDto>.Ok(new PaginationResponseDto<FormSubmissionDto>(records.Select(FormMapper.ToSubmission).ToList(), total, pageNumber, pageSize));
    }
}

internal static class FormSettingsRules
{
    public static Error? Check(FormSettings settings)
    {
        if (settings.EditScope is not ("own" or "all"))
            return new Error(ErrorCode.FieldDataInvalid, "Phạm vi sửa chỉ nhận own (bản ghi của mình) hoặc all.", "settings");
        foreach (var dept in settings.SubmitDepartments)
            if (!Domain.Enums.DepartmentEnums.IsValid(dept))
                return new Error(ErrorCode.FieldDataInvalid, $"Phòng ban '{dept}' không hợp lệ.", "settings");
        if (settings.SubmitLabel.Length is 0 or > 50)
            return new Error(ErrorCode.FieldDataInvalid, "Nhãn nút gửi từ 1 đến 50 ký tự.", "settings");
        return null;
    }

    public static FormSettings Normalize(FormSettings settings) => settings with
    {
        SubmitDepartments = settings.SubmitDepartments.Select(d => Domain.Enums.DepartmentEnums.Normalize(d)!).Distinct().ToList(),
        SubmitRoles = settings.SubmitRoles.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList(),
    };
}

internal static class FormDatasets
{
    public const string ConnectorType = "internal_form";
    public const string ConnectionName = "Biểu mẫu";
    public const string Kind = "form";

    public static readonly (string Key, string Path, string Label, string DataType, string? DisplayType)[] MetaFields =
    [
        ("meta_record_id", "$._meta.record_id", "Mã bản ghi", DataTypes.Text, null),
        ("meta_submitted_at", "$._meta.submitted_at", "Thời gian gửi", DataTypes.DateTime, DisplayTypes.CreatedTime),
        ("meta_updated_at", "$._meta.updated_at", "Cập nhật lần cuối", DataTypes.DateTime, DisplayTypes.ModifiedTime),
        ("meta_submitted_by", "$._meta.submitted_by", "Người gửi (id)", DataTypes.Text, DisplayTypes.CreatedBy),
        ("meta_submitted_by_name", "$._meta.submitted_by_name", "Người gửi", DataTypes.Text, null),
        ("meta_department", "$._meta.department_code", "Phòng ban người gửi", DataTypes.Text, null),
        ("meta_sub_tenant", "$._meta.sub_tenant_id", "Công ty con người gửi", DataTypes.Text, null),
    ];

    public static async Task<DataDataset> EnsureAsync(IApplicationUnitOfWork uow, DynamicForm form, CancellationToken ct)
    {
        var datasets = uow.Repository<DataDataset>();
        if (form.DatasetId is { } existingId
            && await datasets.GetQueryable(x => x.Id == existingId && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct) is { } existing)
        {
            existing.Name = form.Name;
            await datasets.UpdateAsync(existing, ct);
            return existing;
        }

        var connections = uow.Repository<Connection>();
        var connection = await connections.GetQueryable(x => x.ConnectorType == ConnectorType && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (connection is null)
        {
            connection = new Connection
            {
                Id = Guid.NewGuid(),
                Name = ConnectionName,
                ConnectorType = ConnectorType,
                CredentialRef = "internal:forms",
                SyncEnabled = false,
                SyncFrequencyMinutes = 0,
                HealthStatus = "healthy",
                LastSyncStatus = "push",
            };
            await connections.AddAsync(connection, ct);
        }

        var dataset = new DataDataset
        {
            Id = Guid.NewGuid(),
            SubTenantId = form.SubTenantId,
            ConnectionId = connection.Id,
            Code = $"form:{form.Code}",
            Name = form.Name,
            Kind = Kind,
            ExternalRef = form.Id.ToString(),
            LastSyncStatus = "push",
        };
        await datasets.AddAsync(dataset, ct);
        return dataset;
    }

    public static async Task SyncFieldsAsync(IApplicationUnitOfWork uow, DataDataset dataset, FormDefinition definition, CancellationToken ct)
    {
        var repo = uow.Repository<DatasetField>();
        var existing = await repo.GetQueryable(x => x.DatasetId == dataset.Id && !x.IsDeleted, disableTracking: false).ToListAsync(ct);
        var byKey = existing.ToDictionary(x => x.Key);
        var keep = new HashSet<string>();
        var order = 0;

        async Task UpsertAsync(string key, string path, string label, string dataType, string? displayType, string? enumMap)
        {
            keep.Add(key);
            if (byKey.TryGetValue(key, out var field))
            {
                field.Label = label;
                field.JsonPath = path;
                field.DataType = dataType;
                field.DisplayType = displayType;
                field.EnumMapJson = enumMap;
                field.Status = "active";
                field.SortOrder = order++;
                await repo.UpdateAsync(field, ct);
                return;
            }
            await repo.AddAsync(new DatasetField
            {
                Id = Guid.NewGuid(),
                DatasetId = dataset.Id,
                Key = key,
                JsonPath = path,
                Label = label,
                DataType = dataType,
                DisplayType = displayType,
                EnumMapJson = enumMap,
                SortOrder = order++,
                Status = "active",
            }, ct);
        }

        foreach (var input in definition.InputFields)
        {
            var storage = FormRules.StorageOf(input);
            var enumMap = input.Options is { Count: > 0 } options
                ? JsonSerializer.Serialize(options.ToDictionary(o => o.Value, o => o.Label))
                : null;
            await UpsertAsync(input.Key, $"$.{input.Key}", input.Label, storage.DataType, storage.DisplayType, enumMap);
        }
        foreach (var (key, path, label, dataType, displayType) in MetaFields)
            await UpsertAsync(key, path, label, dataType, displayType, null);

        foreach (var removed in existing.Where(x => !keep.Contains(x.Key) && x.Status != "deprecated"))
        {
            removed.Status = "deprecated";
            await repo.UpdateAsync(removed, ct);
        }
        dataset.Columns = definition.InputFields.Select(f => f.Key).ToArray();
    }
}

internal static class FormMapper
{
    public static Error NotFound() => new(ErrorCode.NotFound, "Không tìm thấy form.");

    public static Task<DynamicForm?> FindAsync(IApplicationUnitOfWork uow, Guid id, bool tracking, CancellationToken ct)
        => uow.Repository<DynamicForm>().GetQueryable(x => x.Id == id && !x.IsDeleted, disableTracking: !tracking).FirstOrDefaultAsync(ct);

    public static async Task<DynamicFormVersion?> PublishedVersionAsync(IApplicationUnitOfWork uow, DynamicForm form, CancellationToken ct)
        => form.PublishedVersion is { } v
            ? await uow.Repository<DynamicFormVersion>().GetQueryable(x => x.FormId == form.Id && x.Version == v && !x.IsDeleted).FirstOrDefaultAsync(ct)
            : null;

    public static async Task<FormDefinition?> PublishedDefinitionAsync(IApplicationUnitOfWork uow, DynamicForm form, CancellationToken ct)
        => await PublishedVersionAsync(uow, form, ct) is { } version ? FormDefinition.Parse(version.SchemaJson) : null;

    public static async Task<List<FormListItemDto>> ToListItemsAsync(IApplicationUnitOfWork uow, IReadOnlyCollection<DynamicForm> forms, CancellationToken ct)
    {
        var datasetIds = forms.Where(f => f.DatasetId is not null).Select(f => f.DatasetId!.Value).ToList();
        var counts = await uow.Repository<RawIngestRecord>()
            .GetQueryable(x => datasetIds.Contains(x.DatasetId) && x.BatchId == null && !x.IsDeleted)
            .GroupBy(x => x.DatasetId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var ids = forms.Select(f => f.Id).ToList();
        var published = await uow.Repository<DynamicFormVersion>()
            .GetQueryable(x => ids.Contains(x.FormId) && !x.IsDeleted)
            .Select(x => new { x.FormId, x.Version, x.SchemaJson })
            .ToListAsync(ct);

        return forms.Select(f =>
        {
            var draft = FormDefinition.Parse(f.DraftSchemaJson);
            var current = published.FirstOrDefault(p => p.FormId == f.Id && p.Version == f.PublishedVersion);
            return new FormListItemDto
            {
                Id = f.Id,
                Code = f.Code,
                Name = f.Name,
                Description = f.Description,
                Status = f.Status,
                PublishedVersion = f.PublishedVersion,
                HasUnpublishedChanges = current is null || FormDefinition.Parse(current.SchemaJson).ToJson() != draft.ToJson(),
                FieldCount = draft.InputFields.Count(),
                SubmissionCount = f.DatasetId is { } d ? counts.GetValueOrDefault(d) : 0,
                DatasetId = f.DatasetId,
                Created = f.Created,
                LastModified = f.LastModified,
            };
        }).ToList();
    }

    public static async Task<FormDetailDto> ToDetailAsync(IApplicationUnitOfWork uow, DynamicForm form, CancellationToken ct)
    {
        var item = (await ToListItemsAsync(uow, [form], ct))[0];
        var definition = FormDefinition.Parse(form.DraftSchemaJson);
        var published = await PublishedDefinitionAsync(uow, form, ct);
        var issues = FormRules.Validate(definition);
        if (published is not null)
            issues.AddRange(FormRules.CheckCompatibility(published, definition));
        return new FormDetailDto
        {
            Id = item.Id,
            Code = item.Code,
            Name = item.Name,
            Description = item.Description,
            Status = item.Status,
            PublishedVersion = item.PublishedVersion,
            HasUnpublishedChanges = item.HasUnpublishedChanges,
            FieldCount = item.FieldCount,
            SubmissionCount = item.SubmissionCount,
            DatasetId = item.DatasetId,
            Created = item.Created,
            LastModified = item.LastModified,
            Definition = definition,
            Settings = FormSettings.Parse(form.SettingsJson),
            Issues = issues,
            PublishedKeys = published?.InputFields.Select(f => f.Key).ToList() ?? [],
        };
    }

    public static FormSubmissionDto ToSubmission(RawIngestRecord record)
    {
        var meta = FormPayload.Meta(record.Payload);
        return new FormSubmissionDto
        {
            RecordId = record.ExternalId,
            ReceivedAt = record.ReceivedAt,
            SubmittedBy = FormPayload.Text(meta, "submitted_by"),
            SubmittedByName = FormPayload.Text(meta, "submitted_by_name"),
            DepartmentCode = FormPayload.Text(meta, "department_code"),
            UpdatedAt = DateTimeOffset.TryParse(FormPayload.Text(meta, "updated_at"), out var at) ? at : null,
            Revision = meta is { } m && m.TryGetProperty("revision", out var rev) && rev.TryGetInt32(out var r) ? r : 1,
            Values = FormPayload.Values(record.Payload),
        };
    }
}

internal static class FormPayload
{
    public static JsonElement ToElement(object? value) => value switch
    {
        JsonElement e => e,
        null => JsonSerializer.SerializeToElement<object?>(null),
        _ => JsonSerializer.SerializeToElement(value),
    };

    public static JsonElement? Meta(IReadOnlyDictionary<string, object?> payload)
        => payload.TryGetValue("_meta", out var meta) && ToElement(meta) is { ValueKind: JsonValueKind.Object } m ? m : null;

    public static string? Text(JsonElement? obj, string name)
        => obj is { } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static Dictionary<string, JsonElement> Values(IReadOnlyDictionary<string, object?> payload)
        => payload.Where(kv => !kv.Key.StartsWith('_')).ToDictionary(kv => kv.Key, kv => ToElement(kv.Value));
}
