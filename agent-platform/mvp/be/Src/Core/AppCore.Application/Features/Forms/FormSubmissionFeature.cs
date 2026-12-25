using AppCore.Application.Features.DashboardStudio;
using AppCore.Application.Features.DataStudio.Metrics;
using AppCore.Application.Features.DataStudio.Models;
using AppCore.Application.Features.DataStudio.Query;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities;
using AppCore.Domain.Entities.DataStudio;
using AppCore.Domain.Entities.Forms;
using AppCore.Domain.Enums;
using Json.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.Forms;

public sealed record PublicFormDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public int Version { get; init; }
    public FormDefinition Definition { get; init; } = new();
    public string SubmitLabel { get; init; } = "Lưu";
    public string? SuccessMessage { get; init; }
    public bool AllowUpdate { get; init; }
    public string Mode { get; init; } = "create";
    public string? RecordId { get; init; }
    public Dictionary<string, JsonElement>? Values { get; init; }
    public bool CanSubmit { get; init; }
    public string? Reason { get; init; }
}

public sealed record FormSubmitResultDto(string RecordId, bool Created, bool Duplicate, int Revision);

public sealed record FormFileDto(string Id, string Name, long Size, string ContentType);

public sealed record FormFileContentDto(Stream Content, string ContentType, string FileName);

public sealed record FormSubmittedMessage
{
    public string? TenantCode { get; init; }
    public Guid FormId { get; init; }
    public string FormCode { get; init; } = null!;
    public Guid DatasetId { get; init; }
    public string RecordId { get; init; } = null!;
    public string Mode { get; init; } = null!;
    public DateTimeOffset SubmittedAt { get; init; }
}

public static class FormQueueNames
{
    public const string Submitted = "form-submitted-queue";
    public const string ConsumerGroup = "appcore-form-submitted";
}

public sealed record GetPublicFormQuery(string Code, string? Mode, string? RecordId) : IRequest<BaseResult<PublicFormDto>>;

public sealed record SubmitFormCommand : IRequest<BaseResult<FormSubmitResultDto>>
{
    public string Code { get; set; } = null!;
    public string? IdempotencyKey { get; set; }
    public string Mode { get; init; } = "create";
    public string? RecordId { get; init; }
    public Dictionary<string, JsonElement> Values { get; init; } = [];
    public string? SourceDashboard { get; init; }
}

public sealed record UploadFormFileCommand : IRequest<BaseResult<FormFileDto>>
{
    public string Code { get; init; } = null!;
    public string FieldKey { get; init; } = null!;
    public string FileName { get; init; } = null!;
    public byte[] Content { get; init; } = [];
}

public sealed record GetFormFileQuery(string Code, string FileId, string? Name) : IRequest<BaseResult<FormFileContentDto>>;

public sealed record GetFormFieldOptionsQuery(string Code, string FieldKey, string? Search) : IRequest<BaseResult<List<FormFieldOptionDto>>>;

public sealed record FormFieldOptionDto(string Value, string Label);

public sealed class GetPublicFormHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser)
    : IRequestHandler<GetPublicFormQuery, BaseResult<PublicFormDto>>
{
    public async Task<BaseResult<PublicFormDto>> Handle(GetPublicFormQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var loaded = await FormAccess.LoadAsync(uow, request.Code, ct);
        if (!loaded.Success)
            return BaseResult<PublicFormDto>.Failure(loaded.Errors);
        var (form, version, definition, settings) = loaded.Data;

        var mode = request.Mode == "update" ? "update" : "create";
        var reason = FormAccess.SubmitDenied(form, settings, scope);
        Dictionary<string, JsonElement>? values = null;
        if (mode == "update")
        {
            var record = await FormAccess.FindRecordAsync(uow, form, request.RecordId, ct);
            if (record is null)
                return BaseResult<PublicFormDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy bản ghi cần sửa."));
            reason ??= FormAccess.EditDenied(settings, scope, record);
            values = FormPayload.Values(record.Payload);
        }

        return BaseResult<PublicFormDto>.Ok(new PublicFormDto
        {
            Id = form.Id,
            Code = form.Code,
            Name = form.Name,
            Description = form.Description,
            Version = version.Version,
            Definition = definition,
            SubmitLabel = settings.SubmitLabel,
            SuccessMessage = settings.SuccessMessage,
            AllowUpdate = settings.AllowUpdate,
            Mode = mode,
            RecordId = mode == "update" ? request.RecordId : null,
            Values = values,
            CanSubmit = reason is null,
            Reason = reason,
        });
    }
}

public sealed partial class SubmitFormHandler(
    IApplicationUnitOfWork uow,
    IUserService userService,
    IAuthenticatedUserService authenticatedUser,
    ITenantContext tenantContext,
    IModelQueryService queryService,
    IQueuePublisher publisher,
    ILogger<SubmitFormHandler> logger) : IRequestHandler<SubmitFormCommand, BaseResult<FormSubmitResultDto>>
{
    private const int MaxHistory = 20;

    [GeneratedRegex("^[A-Za-z0-9_-]{8,64}$")]
    private static partial Regex IdempotencyPattern();

    public async Task<BaseResult<FormSubmitResultDto>> Handle(SubmitFormCommand request, CancellationToken ct)
    {
        var isUpdate = request.Mode == "update";
        if (!isUpdate && (request.IdempotencyKey is null || !IdempotencyPattern().IsMatch(request.IdempotencyKey)))
            return BaseResult<FormSubmitResultDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Thiếu header Idempotency-Key hợp lệ (8–64 ký tự chữ, số, '-', '_')."));

        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var loaded = await FormAccess.LoadAsync(uow, request.Code, ct);
        if (!loaded.Success)
            return BaseResult<FormSubmitResultDto>.Failure(loaded.Errors);
        var (form, version, definition, settings) = loaded.Data;
        if (FormAccess.SubmitDenied(form, settings, scope) is { } denied)
            return BaseResult<FormSubmitResultDto>.Failure(new Error(ErrorCode.NoPermission, denied));
        if (form.DatasetId is not { } datasetId)
            return BaseResult<FormSubmitResultDto>.Failure(new Error(ErrorCode.NotFound, "Form chưa có kho dữ liệu — hãy xuất bản lại."));

        var input = new Dictionary<string, JsonElement>(request.Values);
        var userName = (await userService.GetCurrentUserAsync()) is { Success: true } me ? me.Data.FullName : authenticatedUser.UserName;
        foreach (var field in definition.InputFields.Where(f => f.Hidden))
        {
            if (FormDefaults.ServerValue(field.Default, scope, userName) is { } value)
                input[field.Key] = value;
            else
                input.Remove(field.Key);
        }

        var schema = JsonSchema.FromText(version.JsonSchemaJson);
        var (values, errors) = FormRules.ValidateSubmission(definition, schema, input);
        if (errors.Count > 0)
            return BaseResult<FormSubmitResultDto>.Failure(errors);

        var externalId = isUpdate ? request.RecordId ?? "" : $"s-{request.IdempotencyKey}";
        await using var transaction = await uow.BeginTransactionAsync();
        await uow.ExecuteSqlCommandAsync("SELECT pg_advisory_xact_lock(hashtext({0}))", $"form-submit:{datasetId}:{externalId}");

        var records = uow.Repository<RawIngestRecord>();
        var existing = await records
            .GetQueryable(x => x.DatasetId == datasetId && x.ExternalId == externalId && x.BatchId == null && !x.IsDeleted, disableTracking: false)
            .FirstOrDefaultAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var meta = new Dictionary<string, object?>
        {
            ["record_id"] = externalId,
            ["form_code"] = form.Code,
            ["form_version"] = version.Version,
            ["updated_at"] = now.ToString("O"),
            ["updated_by"] = scope.UserId?.ToString(),
            ["updated_by_name"] = userName,
            ["source_dashboard"] = request.SourceDashboard,
        };

        int revision;
        if (!isUpdate)
        {
            if (existing is not null)
                return BaseResult<FormSubmitResultDto>.Ok(new FormSubmitResultDto(externalId, Created: false, Duplicate: true, Revision: 1));
            meta["submitted_at"] = now.ToString("O");
            meta["submitted_by"] = scope.UserId?.ToString();
            meta["submitted_by_name"] = userName;
            meta["department_code"] = scope.DepartmentCodes.FirstOrDefault();
            meta["sub_tenant_id"] = scope.SubTenantId?.ToString();
            meta["idempotency_key"] = request.IdempotencyKey;
            meta["revision"] = revision = 1;

            var payload = values.ToDictionary(kv => kv.Key, kv => (object?)kv.Value);
            payload["_meta"] = meta;
            var dataset = await uow.Repository<DataDataset>().GetQueryable(x => x.Id == datasetId, disableTracking: false).FirstAsync(ct);
            await records.AddAsync(new RawIngestRecord
            {
                Id = Guid.NewGuid(),
                DatasetId = datasetId,
                ConnectionId = dataset.ConnectionId,
                ExternalId = externalId,
                Payload = payload,
                ReceivedAt = now,
                Processed = true,
                ProcessedAt = now,
            }, ct);
            dataset.RowCount += 1;
            dataset.LastSyncedAt = now;
            await uow.Repository<DataDataset>().UpdateAsync(dataset, ct);
        }
        else
        {
            if (existing is null)
                return BaseResult<FormSubmitResultDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy bản ghi cần sửa."));
            if (!settings.AllowUpdate && !scope.IsTenantAdmin)
                return BaseResult<FormSubmitResultDto>.Failure(new Error(ErrorCode.NoPermission, "Form không cho phép sửa bản ghi."));
            if (FormAccess.EditDenied(settings, scope, existing) is { } editDenied)
                return BaseResult<FormSubmitResultDto>.Failure(new Error(ErrorCode.NoPermission, editDenied));

            var old = existing.Payload;
            var oldMeta = FormPayload.Meta(old);
            foreach (var key in new[] { "submitted_at", "submitted_by", "submitted_by_name", "department_code", "sub_tenant_id", "idempotency_key" })
                meta[key] = FormPayload.Text(oldMeta, key);
            revision = (oldMeta is { } om && om.TryGetProperty("revision", out var r) && r.TryGetInt32(out var rv) ? rv : 1) + 1;
            meta["revision"] = revision;

            var formKeys = definition.InputFields.Select(f => f.Key).ToHashSet();
            var payload = old.Where(kv => !kv.Key.StartsWith('_') && !formKeys.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
            foreach (var (key, value) in values)
                payload[key] = value;
            payload["_meta"] = meta;
            var history = old.TryGetValue("_history", out var h) && FormPayload.ToElement(h) is { ValueKind: JsonValueKind.Array } arr
                ? arr.EnumerateArray().Select(e => (object?)e).ToList()
                : [];
            history.Add(new Dictionary<string, object?>
            {
                ["at"] = now.ToString("O"),
                ["by"] = scope.UserId?.ToString(),
                ["by_name"] = userName,
                ["values"] = FormPayload.Values(old),
            });
            payload["_history"] = history.TakeLast(MaxHistory).ToList();

            existing.Payload = payload;
            existing.ReceivedAt = now;
            existing.ProcessedAt = now;
            await records.UpdateAsync(existing, ct);
        }

        await uow.SaveChangesAsync();
        await transaction.CommitAsync(ct);

        await FormEvents.AfterSubmitAsync(uow, queryService, publisher, logger, new FormSubmittedMessage
        {
            TenantCode = tenantContext.TenantCode,
            FormId = form.Id,
            FormCode = form.Code,
            DatasetId = datasetId,
            RecordId = externalId,
            Mode = isUpdate ? "update" : "create",
            SubmittedAt = now,
        }, ct);
        return BaseResult<FormSubmitResultDto>.Ok(new FormSubmitResultDto(externalId, Created: !isUpdate, Duplicate: false, Revision: revision));
    }
}

public sealed class UploadFormFileHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser,
    IFileService files, ITenantContext tenant) : IRequestHandler<UploadFormFileCommand, BaseResult<FormFileDto>>
{
    public async Task<BaseResult<FormFileDto>> Handle(UploadFormFileCommand request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var loaded = await FormAccess.LoadAsync(uow, request.Code, ct);
        if (!loaded.Success)
            return BaseResult<FormFileDto>.Failure(loaded.Errors);
        var (form, _, definition, settings) = loaded.Data;
        if (FormAccess.SubmitDenied(form, settings, scope) is { } denied)
            return BaseResult<FormFileDto>.Failure(new Error(ErrorCode.NoPermission, denied));

        var field = definition.InputFields.FirstOrDefault(f => f.Key == request.FieldKey && f.Type == "file");
        if (field is null)
            return BaseResult<FormFileDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"Form không có trường tệp '{request.FieldKey}'.", "fieldKey"));
        if (FormFiles.Check(field, request.FileName, request.Content.Length) is { } error)
            return BaseResult<FormFileDto>.Failure(error);

        var id = Guid.NewGuid();
        using (var stream = new MemoryStream(request.Content, writable: false))
            await files.UploadFileAsync(FormFiles.Bucket, FormFiles.ObjectName(tenant.TenantId!, form.Id, id), stream, ct);
        var name = FormFiles.CleanName(request.FileName);
        return BaseResult<FormFileDto>.Ok(new FormFileDto(id.ToString(), name, request.Content.Length, FormFiles.ContentType(name)));
    }
}

public sealed class GetFormFileHandler(IApplicationUnitOfWork uow, IFileService files, ITenantContext tenant)
    : IRequestHandler<GetFormFileQuery, BaseResult<FormFileContentDto>>
{
    public async Task<BaseResult<FormFileContentDto>> Handle(GetFormFileQuery request, CancellationToken ct)
    {
        var form = await uow.Repository<DynamicForm>().GetQueryable(x => x.Code == request.Code && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (form is null || !Guid.TryParse(request.FileId, out var id))
            return BaseResult<FormFileContentDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy tệp."));
        var objectName = FormFiles.ObjectName(tenant.TenantId!, form.Id, id);
        if (!await files.FileExistsAsync(FormFiles.Bucket, objectName, ct))
            return BaseResult<FormFileContentDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy tệp."));
        var name = FormFiles.CleanName(request.Name ?? id.ToString());
        return BaseResult<FormFileContentDto>.Ok(new FormFileContentDto(await files.DownloadFileAsync(FormFiles.Bucket, objectName, ct), FormFiles.ContentType(name), name));
    }
}

public sealed class GetFormFieldOptionsHandler(IApplicationUnitOfWork uow, IUserService userService, IAuthenticatedUserService authenticatedUser,
    IMediator mediator) : IRequestHandler<GetFormFieldOptionsQuery, BaseResult<List<FormFieldOptionDto>>>
{
    private const int Limit = 50;

    public async Task<BaseResult<List<FormFieldOptionDto>>> Handle(GetFormFieldOptionsQuery request, CancellationToken ct)
    {
        var scope = await ViewerScopeResolver.ResolveAsync(userService, authenticatedUser, uow, ct);
        var loaded = await FormAccess.LoadAsync(uow, request.Code, ct);
        if (!loaded.Success)
            return BaseResult<List<FormFieldOptionDto>>.Failure(loaded.Errors);
        var definition = loaded.Data.Definition;
        var parts = request.FieldKey.Split('.', 2);
        var field = definition.InputFields.FirstOrDefault(f => f.Key == parts[0]);
        if (field is not null && parts.Length == 2)
            field = field.Columns?.FirstOrDefault(c => c.Key == parts[1]);
        if (field is null)
            return BaseResult<List<FormFieldOptionDto>>.Failure(new Error(ErrorCode.NotFound, $"Form không có trường '{request.FieldKey}'."));
        var term = request.Search?.Trim().ToLower();

        switch (field.Type)
        {
            case "user":
            {
                var query = uow.Repository<User>().GetQueryable(x => !x.IsDeleted && x.IsActive);
                if (!scope.IsTenantAdmin && scope.SubTenantId is { } sub)
                    query = query.Where(x => x.SubTenantId == sub);
                if (!string.IsNullOrEmpty(term))
                    query = query.Where(x => x.FullName.ToLower().Contains(term));
                var users = await query.OrderBy(x => x.FullName).Take(Limit).Select(x => new FormFieldOptionDto(x.Id.ToString(), x.FullName)).ToListAsync(ct);
                return BaseResult<List<FormFieldOptionDto>>.Ok(users);
            }
            case "sub_tenant":
            {
                var query = uow.Repository<SubTenant>().GetQueryable(x => !x.IsDeleted);
                if (!string.IsNullOrEmpty(term))
                    query = query.Where(x => x.Name.ToLower().Contains(term));
                var subs = await query.OrderBy(x => x.Name).Take(Limit).Select(x => new FormFieldOptionDto(x.Id.ToString(), x.Name)).ToListAsync(ct);
                return BaseResult<List<FormFieldOptionDto>>.Ok(subs);
            }
            case "department":
                return BaseResult<List<FormFieldOptionDto>>.Ok(DepartmentEnums.Codes
                    .Select(c => new FormFieldOptionDto(c, DepartmentEnums.GetLabel(c) ?? c))
                    .Where(o => string.IsNullOrEmpty(term) || o.Label.ToLower().Contains(term))
                    .ToList());
        }

        if (field.Options is { Count: > 0 } options)
            return BaseResult<List<FormFieldOptionDto>>.Ok(options
                .Where(o => string.IsNullOrEmpty(term) || o.Label.ToLower().Contains(term))
                .Select(o => new FormFieldOptionDto(o.Value, o.Label)).ToList());
        if (field.OptionsSource is not { } source)
            return BaseResult<List<FormFieldOptionDto>>.Ok([]);

        var values = await mediator.Send<GetFieldValuesQuery, BaseResult<List<FieldValueDto>>>(new GetFieldValuesQuery
        {
            ModelId = source.ModelId,
            Field = source.Field,
            Search = request.Search,
            PageSize = Limit,
            Scope = DashboardStudio.Viewer.ViewerAccessScopes.DataScopeOf(scope),
        }, ct);
        return values.Success
            ? BaseResult<List<FormFieldOptionDto>>.Ok(values.Data
                .Select(v => DashboardStudio.Dashboards.DashboardItemData.LabelOf(v.Value))
                .Distinct()
                .Select(label => new FormFieldOptionDto(label, label)).ToList())
            : BaseResult<List<FormFieldOptionDto>>.Failure(values.Errors);
    }
}

internal static class FormAccess
{
    public sealed record Loaded(DynamicForm Form, DynamicFormVersion Version, FormDefinition Definition, FormSettings Settings);

    public static async Task<BaseResult<Loaded>> LoadAsync(IApplicationUnitOfWork uow, string code, CancellationToken ct)
    {
        var forms = uow.Repository<DynamicForm>().GetQueryable(x => !x.IsDeleted);
        var form = Guid.TryParse(code, out var id)
            ? await forms.FirstOrDefaultAsync(x => x.Id == id, ct)
            : await forms.FirstOrDefaultAsync(x => x.Code == code, ct);
        if (form is null || form.PublishedVersion is null)
            return BaseResult<Loaded>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy form hoặc form chưa được xuất bản."));
        var version = await FormMapper.PublishedVersionAsync(uow, form, ct);
        if (version is null)
            return BaseResult<Loaded>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy bản xuất bản của form."));
        return BaseResult<Loaded>.Ok(new Loaded(form, version, FormDefinition.Parse(version.SchemaJson), FormSettings.Parse(form.SettingsJson)));
    }

    public static string? SubmitDenied(DynamicForm form, FormSettings settings, ViewerScope scope)
    {
        if (form.Status != "published")
            return "Form đã đóng, không nhận thêm dữ liệu.";
        if (scope.IsTenantAdmin)
            return null;
        if (settings.SubmitDepartments.Count > 0 && !settings.SubmitDepartments.Any(d => scope.DepartmentCodes.Contains(d, StringComparer.OrdinalIgnoreCase)))
            return "Phòng ban của bạn không được gửi form này.";
        static string Normalize(string role) => role.Replace("_", "").Replace("-", "").ToLowerInvariant();
        if (settings.SubmitRoles.Count > 0 && !settings.SubmitRoles.Any(r => scope.SystemRoles.Any(m => Normalize(m) == Normalize(r))))
            return "Vai trò của bạn không được gửi form này.";
        return null;
    }

    public static string? EditDenied(FormSettings settings, ViewerScope scope, RawIngestRecord record)
    {
        if (scope.IsTenantAdmin)
            return null;
        if (!settings.AllowUpdate)
            return "Form không cho phép sửa bản ghi.";
        if (settings.EditScope == "all")
            return null;
        var owner = FormPayload.Text(FormPayload.Meta(record.Payload), "submitted_by");
        return owner is not null && owner == scope.UserId?.ToString() ? null : "Bạn chỉ được sửa bản ghi do mình gửi.";
    }

    public static async Task<RawIngestRecord?> FindRecordAsync(IApplicationUnitOfWork uow, DynamicForm form, string? recordId, CancellationToken ct)
    {
        if (form.DatasetId is not { } datasetId || string.IsNullOrWhiteSpace(recordId))
            return null;
        return await uow.Repository<RawIngestRecord>()
            .GetQueryable(x => x.DatasetId == datasetId && x.ExternalId == recordId && x.BatchId == null && !x.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }
}

internal static class FormDefaults
{
    public static JsonElement? ServerValue(JsonElement? template, ViewerScope scope, string? userName)
    {
        if (template is not { } t)
            return null;
        if (t.ValueKind != JsonValueKind.String)
            return t;
        var text = t.GetString()!.Trim();
        var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        object? value = text switch
        {
            "{{user.id}}" => scope.UserId?.ToString(),
            "{{user.name}}" => userName,
            "{{user.departmentCode}}" => scope.DepartmentCodes.FirstOrDefault(),
            "{{user.subTenantId}}" => scope.SubTenantId?.ToString(),
            "{{now}}" => now.ToString("yyyy-MM-dd'T'HH:mm:sszzz"),
            "{{today}}" => now.ToString("yyyy-MM-dd"),
            _ when text.Contains("{{") => null,
            _ => text,
        };
        return value is null ? null : JsonSerializer.SerializeToElement(value);
    }
}

internal static class FormEvents
{
    public static async Task AfterSubmitAsync(IApplicationUnitOfWork uow, IModelQueryService queryService, IQueuePublisher publisher,
        ILogger logger, FormSubmittedMessage message, CancellationToken ct)
    {
        try
        {
            var modelIds = await uow.Repository<DataDependency>()
                .GetQueryable(x => x.SourceType == DependencyTypes.Model && x.TargetType == DependencyTypes.Dataset && x.TargetId == message.DatasetId && !x.IsDeleted)
                .Select(x => x.SourceId).Distinct().ToListAsync(ct);
            foreach (var modelId in modelIds)
                await queryService.InvalidateAsync(modelId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không xoá được cache model sau khi gửi form {FormCode}", message.FormCode);
        }

        try
        {
            await publisher.PublishAsync(FormQueueNames.Submitted, message, message.RecordId, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không phát được sự kiện form.submitted cho form {FormCode}", message.FormCode);
        }
    }
}

internal static partial class FormFiles
{
    public const string Bucket = "dashboard-assets";
    public const long DefaultMaxBytes = 10 * 1024 * 1024;
    public const long HardMaxBytes = 25 * 1024 * 1024;

    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".xls"] = "application/vnd.ms-excel",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".doc"] = "application/msword",
        [".csv"] = "text/csv",
        [".txt"] = "text/plain",
        [".zip"] = "application/zip",
    };

    public static string ObjectName(string tenantId, Guid formId, Guid fileId) => $"forms/{tenantId}/{formId:N}/{fileId:N}";

    public static string ContentType(string name) => Types.GetValueOrDefault(Path.GetExtension(name), "application/octet-stream");

    public static Error? Check(FormField field, string fileName, long size)
    {
        if (size == 0)
            return new Error(ErrorCode.FieldDataInvalid, "Tệp rỗng.", field.Key);
        var max = field.MaxSizeMb is { } mb ? Math.Min((long)(mb * 1024 * 1024), HardMaxBytes) : DefaultMaxBytes;
        if (size > max)
            return new Error(ErrorCode.FieldDataInvalid, $"{field.Label}: tệp tối đa {max / 1024 / 1024} MB.", field.Key);
        var ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        var allowed = field.Accept is { Count: > 0 } accept
            ? accept.Select(a => a.StartsWith('.') ? a.ToLowerInvariant() : "." + a.ToLowerInvariant()).Where(Types.ContainsKey).ToHashSet()
            : Types.Keys.ToHashSet();
        if (!allowed.Contains(ext))
            return new Error(ErrorCode.FieldDataInvalid, $"{field.Label}: chỉ nhận {string.Join(", ", allowed.Order())}.", field.Key);
        return null;
    }

    public static string CleanName(string name)
    {
        var clean = UnsafeChars().Replace(Path.GetFileName(name ?? ""), "_").Trim();
        return clean.Length == 0 ? "tep" : clean.Length > 200 ? clean[^200..] : clean;
    }

    [GeneratedRegex(@"[^\p{L}\p{N}._ ()-]+")]
    private static partial Regex UnsafeChars();
}
