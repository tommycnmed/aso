using AppCore.Application.Features.Forms;
using AppCore.Application.Interfaces;
using AppCore.Application.Wrappers;
using AppCore.Domain.Enums;
using AppCore.WebApi.Infrastructure.Attributes;
using AppCore.WebApi.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.WebApi.Endpoints.Tenants;

public class FormsEndpoints : EndpointGroupBase
{
    public override string GroupName => "forms";

    public override void Map(RouteGroupBuilder builder)
    {
        builder.MapGet(Form, "{code}").Produces<BaseResult<PublicFormDto>>();
        builder.MapPost(Submit, "{code}/submissions").Produces<BaseResult<FormSubmitResultDto>>(StatusCodes.Status201Created);
        builder.MapPost(UploadFile, "{code}/files").DisableAntiforgery().Produces<BaseResult<FormFileDto>>();
        builder.MapGet(File, "{code}/files/{fileId}").Produces(StatusCodes.Status200OK, contentType: "application/octet-stream");
        builder.MapGet(FieldOptions, "{code}/fields/{key}/options").Produces<BaseResult<List<FormFieldOptionDto>>>();
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> Form(IMediator mediator, string code, string? mode = null, string? recordId = null, CancellationToken ct = default)
        => Respond(await mediator.Send<GetPublicFormQuery, BaseResult<PublicFormDto>>(new GetPublicFormQuery(code, mode, recordId), ct));

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> Submit(IMediator mediator, string code, SubmitFormCommand command,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null, CancellationToken ct = default)
    {
        command.Code = code;
        command.IdempotencyKey = idempotencyKey;
        var result = await mediator.Send<SubmitFormCommand, BaseResult<FormSubmitResultDto>>(command, ct);
        return result.Success && result.Data.Created ? Results.Json(result, statusCode: StatusCodes.Status201Created) : Respond(result);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> UploadFile(IMediator mediator, string code, IFormFile file, [FromForm] string field, CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
            return Respond(BaseResult<FormFileDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Chọn tệp để tải lên.", "file")));
        if (file.Length > 25 * 1024 * 1024)
            return Respond(BaseResult<FormFileDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Tệp tối đa 25 MB.", "file")));
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return Respond(await mediator.Send<UploadFormFileCommand, BaseResult<FormFileDto>>(new UploadFormFileCommand
        {
            Code = code, FieldKey = field, FileName = file.FileName, Content = buffer.ToArray(),
        }, ct));
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> File(IMediator mediator, HttpContext http, string code, string fileId, string? name = null, CancellationToken ct = default)
    {
        var result = await mediator.Send<GetFormFileQuery, BaseResult<FormFileContentDto>>(new GetFormFileQuery(code, fileId, name), ct);
        if (!result.Success)
            return Respond(result);
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
    }

    [RequireRole(SystemRoleTypes.Tenant.Admin, SystemRoleTypes.Tenant.User)]
    public async Task<IResult> FieldOptions(IMediator mediator, string code, string key, string? search = null, CancellationToken ct = default)
        => Respond(await mediator.Send<GetFormFieldOptionsQuery, BaseResult<List<FormFieldOptionDto>>>(new GetFormFieldOptionsQuery(code, key, search), ct));

    private static IResult Respond<T>(BaseResult<T> result)
    {
        if (result.Success)
            return Results.Ok(result);
        var status = result.Errors?.FirstOrDefault()?.ErrorCode switch
        {
            ErrorCode.NoPermission => StatusCodes.Status403Forbidden,
            ErrorCode.NotFound => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest,
        };
        return Results.Json(result, statusCode: status);
    }
}
