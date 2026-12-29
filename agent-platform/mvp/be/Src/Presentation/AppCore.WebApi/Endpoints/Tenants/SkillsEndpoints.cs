using AppCore.Application.Features.Skills;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class SkillsEndpoints : EndpointGroupBase
{
    public override string GroupName => "skills";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(List, "");
        builder.MapGet(ById, "{id:guid}");
        builder.MapPost(ImportZip, "import");
        builder.MapPost(ImportFiles, "import-files");
        builder.MapGet(Version, "{id:guid}/versions/{version:int}");
        builder.MapGet(Diff, "{id:guid}/diff");
        builder.MapPost(Publish, "{id:guid}/versions/{version:int}/publish");
        builder.MapPut(SetStatus, "{id:guid}/status");
        builder.MapDelete(Delete, "{id:guid}");
        builder.MapPut(SaveAssignments, "{id:guid}/assignments");
        builder.MapPut(SaveCustomization, "{id:guid}/customizations");
        builder.MapPost(Review, "customizations/{customizationId:guid}/review");
        builder.MapDelete(DeleteCustomization, "customizations/{customizationId:guid}");
        builder.MapGet(Preview, "{id:guid}/preview");

        builder.MapGet(Mine, "mine");
        builder.MapGet(MineByCode, "mine/{code}");
        builder.MapGet(MineFile, "mine/{code}/files");
        builder.MapGet(MineExport, "mine/{code}/export");
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<List<SkillListItemDto>>> List(IMediator mediator, CancellationToken ct = default)
        => await mediator.Send<ListSkillsQuery, BaseResult<List<SkillListItemDto>>>(new ListSkillsQuery(), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SkillDetailDto>> ById(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<GetSkillQuery, BaseResult<SkillDetailDto>>(new GetSkillQuery(id), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<IResult> ImportZip(HttpRequest request, IMediator mediator, Guid? skillId = null, string? changelog = null,
        CancellationToken ct = default)
    {
        var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, ct)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > SkillPackage.MaxZipBytes)
                return Results.Json(BaseResult<SkillImportResultDto>.Failure(new Error(ErrorCode.FieldDataInvalid,
                    $"File zip lớn hơn {SkillPackage.MaxZipBytes / 1024 / 1024} MB.")), statusCode: StatusCodes.Status413PayloadTooLarge);
        }
        buffer.Position = 0;
        return Results.Ok(await mediator.Send<ImportSkillCommand, BaseResult<SkillImportResultDto>>(
            new ImportSkillCommand { SkillId = skillId, Zip = buffer, Changelog = changelog }, ct));
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SkillImportResultDto>> ImportFiles(IMediator mediator, ImportSkillCommand command, CancellationToken ct = default)
        => await mediator.Send<ImportSkillCommand, BaseResult<SkillImportResultDto>>(command with { Zip = null }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SkillVersionContentDto>> Version(IMediator mediator, Guid id, int version, CancellationToken ct = default)
        => await mediator.Send<GetSkillVersionQuery, BaseResult<SkillVersionContentDto>>(new GetSkillVersionQuery(id, version), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SkillDiffDto>> Diff(IMediator mediator, Guid id, int from, int to, CancellationToken ct = default)
        => await mediator.Send<DiffSkillVersionsQuery, BaseResult<SkillDiffDto>>(new DiffSkillVersionsQuery(id, from, to), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SkillDetailDto>> Publish(IMediator mediator, Guid id, int version, CancellationToken ct = default)
        => await mediator.Send<PublishSkillVersionCommand, BaseResult<SkillDetailDto>>(new PublishSkillVersionCommand(id, version), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult> Delete(IMediator mediator, Guid id, CancellationToken ct = default)
        => await mediator.Send<DeleteSkillCommand, BaseResult>(new DeleteSkillCommand(id), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SkillDetailDto>> SetStatus(IMediator mediator, Guid id, SkillStatusBody body, CancellationToken ct = default)
        => await mediator.Send<SetSkillStatusCommand, BaseResult<SkillDetailDto>>(new SetSkillStatusCommand(id, body.Status), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<List<SkillAssignmentDto>>> SaveAssignments(IMediator mediator, Guid id,
        SaveSkillAssignmentsCommand command, CancellationToken ct = default)
    {
        command.SkillId = id;
        return await mediator.Send<SaveSkillAssignmentsCommand, BaseResult<List<SkillAssignmentDto>>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<SkillCustomizationDto>> SaveCustomization(IMediator mediator, Guid id,
        UpsertSkillCustomizationCommand command, CancellationToken ct = default)
    {
        command.SkillId = id;
        return await mediator.Send<UpsertSkillCustomizationCommand, BaseResult<SkillCustomizationDto>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<SkillCustomizationDto>> Review(IMediator mediator, Guid customizationId,
        ReviewSkillCustomizationCommand command, CancellationToken ct = default)
    {
        command.Id = customizationId;
        return await mediator.Send<ReviewSkillCustomizationCommand, BaseResult<SkillCustomizationDto>>(command, ct);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult> DeleteCustomization(IMediator mediator, Guid customizationId, CancellationToken ct = default)
        => await mediator.Send<DeleteSkillCustomizationCommand, BaseResult>(new DeleteSkillCustomizationCommand(customizationId), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin)]
    public async Task<BaseResult<MySkillContentDto>> Preview(IMediator mediator, Guid id, Guid? subTenantId = null,
        string[]? departments = null, CancellationToken ct = default)
        => await mediator.Send<PreviewSkillQuery, BaseResult<MySkillContentDto>>(new PreviewSkillQuery
        {
            SkillId = id, SubTenantId = subTenantId, DepartmentCodes = (departments ?? []).ToList(),
        }, ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<List<MySkillDto>>> Mine(IMediator mediator, CancellationToken ct = default)
        => await mediator.Send<ListMySkillsQuery, BaseResult<List<MySkillDto>>>(new ListMySkillsQuery(), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<MySkillContentDto>> MineByCode(IMediator mediator, string code, string channel = "mcp",
        CancellationToken ct = default)
        => await mediator.Send<GetMySkillQuery, BaseResult<MySkillContentDto>>(new GetMySkillQuery(code, channel), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<BaseResult<MySkillFileDto>> MineFile(IMediator mediator, string code, string path, CancellationToken ct = default)
        => await mediator.Send<GetMySkillFileQuery, BaseResult<MySkillFileDto>>(new GetMySkillFileQuery(code, path), ct);

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> MineExport(IMediator mediator, string code, CancellationToken ct = default)
    {
        var result = await mediator.Send<ExportMySkillQuery, BaseResult<SkillExportDto>>(new ExportMySkillQuery(code), ct);
        return result.Success
            ? Results.File(result.Data.Content, "application/zip", result.Data.FileName)
            : Results.Json(result, statusCode: StatusCodes.Status404NotFound);
    }
}

public sealed record SkillStatusBody(string Status);
