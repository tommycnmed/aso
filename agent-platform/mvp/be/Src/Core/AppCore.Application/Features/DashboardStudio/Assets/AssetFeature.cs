using AppCore.Application.DTOs;
using AppCore.Application.Interfaces;
using AppCore.Application.Interfaces.InternalServices;
using AppCore.Application.Wrappers;
using AppCore.Domain.Entities.DashboardStudio;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Features.DashboardStudio.Assets;

public sealed record AssetDto(Guid Id, string FileName, string ContentType, long Size, int? Width, int? Height, string Url, DateTimeOffset Created);

public sealed record UploadAssetCommand : IRequest<BaseResult<AssetDto>>
{
    public string FileName { get; init; } = null!;
    public byte[] Content { get; init; } = [];
}

public sealed record GetAssetsQuery : IRequest<PagedResponse<AssetDto>>
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 60;
    public string? Search { get; init; }
}

public sealed record DeleteAssetCommand(Guid Id) : IRequest<BaseResult>;

public sealed record GetPublicAssetQuery(string TenantId, string File) : IRequest<BaseResult<PublicAssetDto>>;

public sealed record PublicAssetDto(Stream Content, string ContentType);

public sealed class UploadAssetHandler(IApplicationUnitOfWork uow, IFileService files, ITenantContext tenant)
    : IRequestHandler<UploadAssetCommand, BaseResult<AssetDto>>
{
    public async Task<BaseResult<AssetDto>> Handle(UploadAssetCommand request, CancellationToken ct)
    {
        var tenantId = tenant.TenantId;
        if (string.IsNullOrWhiteSpace(tenantId))
            return BaseResult<AssetDto>.Failure(new Error(ErrorCode.TenantNotFound, "Không xác định được tenant."));
        if (request.Content.Length == 0)
            return BaseResult<AssetDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Tệp rỗng.", "file"));
        if (request.Content.Length > AssetRules.MaxBytes)
            return BaseResult<AssetDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Ảnh tối đa 5 MB.", "file"));

        var kind = AssetRules.Detect(request.Content);
        if (kind is null)
            return BaseResult<AssetDto>.Failure(new Error(ErrorCode.FieldDataInvalid, "Chỉ nhận ảnh PNG, JPG, WEBP, GIF hoặc SVG.", "file"));
        if (kind.Value.Extension == ".svg" && AssetRules.UnsafeSvg(request.Content) is { } reason)
            return BaseResult<AssetDto>.Failure(new Error(ErrorCode.FieldDataInvalid, $"SVG chứa nội dung không an toàn ({reason}).", "file"));

        var id = Guid.NewGuid();
        var objectName = AssetRules.ObjectName(tenantId, id, kind.Value.Extension);
        using (var stream = new MemoryStream(request.Content, writable: false))
            await files.UploadFileAsync(AssetRules.Bucket, objectName, stream, ct);

        var (width, height) = AssetRules.Dimensions(request.Content);
        var asset = new DashboardAsset
        {
            Id = id,
            FileName = AssetRules.CleanFileName(request.FileName),
            ContentType = kind.Value.ContentType,
            Size = request.Content.Length,
            StorageKey = objectName,
            Width = width,
            Height = height,
        };
        await uow.Repository<DashboardAsset>().AddAsync(asset, ct);
        await uow.SaveChangesAsync();
        return BaseResult<AssetDto>.Ok(AssetRules.ToDto(asset));
    }
}

public sealed class GetAssetsHandler(IApplicationUnitOfWork uow) : IRequestHandler<GetAssetsQuery, PagedResponse<AssetDto>>
{
    public async Task<PagedResponse<AssetDto>> Handle(GetAssetsQuery request, CancellationToken ct)
    {
        var query = uow.Repository<DashboardAsset>().GetQueryable(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(x => x.FileName.ToLower().Contains(term));
        }
        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var pageNumber = Math.Max(request.PageNumber, 1);
        var total = await query.CountAsync(ct);
        var assets = await query.OrderByDescending(x => x.Created).Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return PagedResponse<AssetDto>.Ok(new PaginationResponseDto<AssetDto>(assets.Select(AssetRules.ToDto).ToList(), total, pageNumber, pageSize));
    }
}

public sealed class DeleteAssetHandler(IApplicationUnitOfWork uow, IFileService files, IAuthenticatedUserService user) : IRequestHandler<DeleteAssetCommand, BaseResult>
{
    public async Task<BaseResult> Handle(DeleteAssetCommand request, CancellationToken ct)
    {
        var repo = uow.Repository<DashboardAsset>();
        var asset = await repo.GetQueryable(x => x.Id == request.Id && !x.IsDeleted, disableTracking: false).FirstOrDefaultAsync(ct);
        if (asset is null)
            return BaseResult.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy ảnh."));
        await repo.SoftDeleteAsync(asset, user.UserName ?? user.UserId, ct);
        await uow.SaveChangesAsync();
        await files.DeleteFileAsync(AssetRules.Bucket, asset.StorageKey, ct);
        return BaseResult.Ok();
    }
}

public sealed class GetPublicAssetHandler(IFileService files) : IRequestHandler<GetPublicAssetQuery, BaseResult<PublicAssetDto>>
{
    public async Task<BaseResult<PublicAssetDto>> Handle(GetPublicAssetQuery request, CancellationToken ct)
    {
        var match = AssetRules.PublicFile().Match(request.File ?? "");
        if (!AssetRules.TenantPattern().IsMatch(request.TenantId ?? "") || !match.Success)
            return BaseResult<PublicAssetDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy ảnh."));
        var ext = match.Groups["ext"].Value.ToLowerInvariant();
        try
        {
            var stream = await files.DownloadFileAsync(AssetRules.Bucket, $"{request.TenantId}/{request.File!.ToLowerInvariant()}", ct);
            return BaseResult<PublicAssetDto>.Ok(new PublicAssetDto(stream, AssetRules.ContentTypeOf("." + ext)));
        }
        catch (Exception)
        {
            return BaseResult<PublicAssetDto>.Failure(new Error(ErrorCode.NotFound, "Không tìm thấy ảnh."));
        }
    }
}

public static partial class AssetRules
{
    public const string Bucket = "dashboard-assets";
    public const long MaxBytes = 5 * 1024 * 1024;

    public static string ObjectName(string tenantId, Guid id, string extension) => $"{tenantId}/{id:N}{extension}";

    public static string PublicUrl(string storageKey) => $"/api/public/assets/{storageKey}";

    public static AssetDto ToDto(DashboardAsset a) => new(a.Id, a.FileName, a.ContentType, a.Size, a.Width, a.Height, PublicUrl(a.StorageKey), a.Created);

    public static (string Extension, string ContentType)? Detect(byte[] b)
    {
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return (".png", "image/png");
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return (".jpg", "image/jpeg");
        if (b.Length >= 6 && Encoding.ASCII.GetString(b, 0, 4) == "GIF8") return (".gif", "image/gif");
        if (b.Length >= 12 && Encoding.ASCII.GetString(b, 0, 4) == "RIFF" && Encoding.ASCII.GetString(b, 8, 4) == "WEBP") return (".webp", "image/webp");
        var head = Encoding.UTF8.GetString(b, 0, Math.Min(b.Length, 1024)).TrimStart('﻿', ' ', '\r', '\n', '\t');
        if ((head.StartsWith("<svg", StringComparison.OrdinalIgnoreCase) || head.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase))
            && Encoding.UTF8.GetString(b).Contains("<svg", StringComparison.OrdinalIgnoreCase))
            return (".svg", "image/svg+xml");
        return null;
    }

    public static string? UnsafeSvg(byte[] content)
    {
        var text = Encoding.UTF8.GetString(content);
        if (Regex.IsMatch(text, @"<\s*script", RegexOptions.IgnoreCase)) return "thẻ script";
        if (Regex.IsMatch(text, @"\son[a-z]+\s*=", RegexOptions.IgnoreCase)) return "thuộc tính sự kiện on*";
        if (Regex.IsMatch(text, @"javascript\s*:", RegexOptions.IgnoreCase)) return "javascript:";
        if (Regex.IsMatch(text, @"<\s*foreignObject", RegexOptions.IgnoreCase)) return "foreignObject";
        if (Regex.IsMatch(text, @"<!ENTITY", RegexOptions.IgnoreCase)) return "khai báo ENTITY";
        if (Regex.IsMatch(text, @"(href|src)\s*=\s*[""'](?!#|data:image/)", RegexOptions.IgnoreCase)) return "tham chiếu tài nguyên ngoài";
        return null;
    }

    public static (int? Width, int? Height) Dimensions(byte[] b)
    {
        try
        {
            if (b.Length >= 24 && b[0] == 0x89 && b[1] == 0x50)
                return (BigEndian(b, 16), BigEndian(b, 20));
            if (b.Length >= 10 && b[0] == (byte)'G' && b[1] == (byte)'I')
                return (b[6] | (b[7] << 8), b[8] | (b[9] << 8));
            if (b.Length >= 4 && b[0] == 0xFF && b[1] == 0xD8)
            {
                var i = 2;
                while (i + 9 < b.Length)
                {
                    if (b[i] != 0xFF) { i++; continue; }
                    var marker = b[i + 1];
                    var length = (b[i + 2] << 8) | b[i + 3];
                    if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                        return ((b[i + 7] << 8) | b[i + 8], (b[i + 5] << 8) | b[i + 6]);
                    i += 2 + length;
                }
            }
        }
        catch (IndexOutOfRangeException)
        {
        }
        return (null, null);
    }

    private static int BigEndian(byte[] b, int offset) => (b[offset] << 24) | (b[offset + 1] << 16) | (b[offset + 2] << 8) | b[offset + 3];

    public static string ContentTypeOf(string extension) => extension switch
    {
        ".png" => "image/png",
        ".jpg" => "image/jpeg",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".svg" => "image/svg+xml",
        _ => "application/octet-stream",
    };

    public static string CleanFileName(string? name)
    {
        var clean = Path.GetFileName(name ?? "").Trim();
        clean = string.Concat(clean.Where(c => !char.IsControl(c)));
        return string.IsNullOrWhiteSpace(clean) ? "anh" : clean.Length > 255 ? clean[..255] : clean;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{1,100}$")]
    public static partial Regex TenantPattern();

    [GeneratedRegex("^[0-9a-fA-F]{32}\\.(?<ext>png|jpg|gif|webp|svg)$")]
    public static partial Regex PublicFile();
}
