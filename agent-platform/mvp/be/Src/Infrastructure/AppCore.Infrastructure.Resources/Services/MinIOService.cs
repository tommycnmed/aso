using AppCore.Application.Interfaces;
using AppCore.Infrastructure.Resources.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Infrastructure.Resources.Services;

public class MinIOService : IFileService
{
    private readonly IMinioClient _minioClient;
    private readonly MinioSettings _minioSettings;
    private readonly ILogger<MinIOService> _logger;

    public MinIOService(IOptions<MinioSettings> minioSettings, ILogger<MinIOService> logger)
    {
        _minioSettings = minioSettings.Value;
        _logger = logger;

        var endpoint = _minioSettings.Endpoint;
        if (endpoint.Contains("://", StringComparison.Ordinal) && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
        {
            endpoint = uri.Host;
            if (!uri.IsDefaultPort)
            {
                endpoint = $"{uri.Host}:{uri.Port}";
            }
        }

        _minioClient = new MinioClient()
            .WithEndpoint(endpoint)
            .WithCredentials(_minioSettings.AccessKey, _minioSettings.SecretKey)
            .WithRegion(_minioSettings.Region)
            .WithSSL(_minioSettings.UseSSL)
            .Build();
    }

    public async Task<string> UploadFileAsync(string bucketName, string objectName, string filePath, string contentType = "application/octet-stream", CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting upload: {ObjectName} to bucket {BucketName} from {FilePath}", objectName, bucketName, filePath);
            
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"File not found: {filePath}");
            }

            var fileInfo = new FileInfo(filePath);
            _logger.LogInformation("File size: {FileSize} bytes", fileInfo.Length);

            await EnsureBucketExistsAsync(bucketName, cancellationToken);

            var putObjectArgs = new PutObjectArgs()
                .WithBucket(bucketName)
                .WithObject(objectName)
                .WithFileName(filePath)
                .WithContentType(contentType);

            await _minioClient.PutObjectAsync(putObjectArgs, cancellationToken);
            _logger.LogInformation("File uploaded successfully: {ObjectName} to bucket {BucketName}", objectName, bucketName);
            
            return $"{bucketName}/{objectName}";
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogError(ex, "Upload timeout or cancelled for {ObjectName} to bucket {BucketName}", objectName, bucketName);
            throw new Exception($"Upload timeout: The operation was cancelled. Check network connection and MinIO server status.", ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading file {ObjectName} to bucket {BucketName}. Exception type: {ExceptionType}", 
                objectName, bucketName, ex.GetType().Name);
            throw;
        }
    }

    public async Task<string> UploadFileAsync(string bucketName, string objectName, Stream stream, CancellationToken cancellationToken = default)
    {
        MemoryStream? bufferedStream = null;
        try
        {
            _logger.LogInformation(
                "UploadFileAsync called — Bucket: {BucketName}, Object: {ObjectName}, " +
                "Stream.CanRead: {CanRead}, Stream.CanSeek: {CanSeek}, Stream.CanWrite: {CanWrite}",
                bucketName, objectName, stream.CanRead, stream.CanSeek, stream.CanWrite);

            await EnsureBucketExistsAsync(bucketName, cancellationToken);

            Stream uploadStream;
            long objectSize;

            if (!stream.CanSeek)
            {
                _logger.LogInformation("Stream is not seekable — buffering to MemoryStream for {ObjectName}", objectName);
                bufferedStream = new MemoryStream();
                await stream.CopyToAsync(bufferedStream, cancellationToken);
                bufferedStream.Position = 0;
                uploadStream = bufferedStream;
            }
            else
            {
                stream.Seek(0, SeekOrigin.Begin);
                uploadStream = stream;
            }

            objectSize = uploadStream.Length;
            _logger.LogInformation(
                "Stream ready — ObjectSize: {ObjectSize} bytes, Bucket: {BucketName}, Object: {ObjectName}",
                objectSize, bucketName, objectName);

            if (objectSize <= 0)
            {
                _logger.LogWarning("Stream size is {ObjectSize} — upload may fail due to empty or unreadable stream for {ObjectName}", objectSize, objectName);
            }

            var putObjectArgs = new PutObjectArgs()
                .WithBucket(bucketName)
                .WithObject(objectName)
                .WithStreamData(uploadStream)
                .WithObjectSize(objectSize)
                .WithContentType("application/octet-stream");

            await _minioClient.PutObjectAsync(putObjectArgs, cancellationToken);
            _logger.LogInformation("File uploaded successfully from stream: {ObjectName} to bucket {BucketName}, Size: {ObjectSize} bytes", objectName, bucketName, objectSize);

            return $"{bucketName}/{objectName}";
        }
        catch (Minio.Exceptions.AuthorizationException ex)
        {
            _logger.LogError(ex,
                "AuthorizationException uploading {ObjectName} to {BucketName}. " +
                "Endpoint: {Endpoint}, UseSSL: {UseSSL}, AccessKey: {AccessKey}. " +
                "Likely cause: wrong credentials, clock skew, or endpoint mismatch.",
                objectName, bucketName,
                _minioSettings.Endpoint, _minioSettings.UseSSL,
                _minioSettings.AccessKey);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading file from stream {ObjectName} to bucket {BucketName}. ExceptionType: {ExceptionType}",
                objectName, bucketName, ex.GetType().Name);
            throw;
        }
        finally
        {
            if (bufferedStream != null)
            {
                await bufferedStream.DisposeAsync();
            }
        }
    }

    public async Task DownloadFileAsync(string bucketName, string objectName, string filePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var getObjectArgs = new GetObjectArgs()
                .WithBucket(bucketName)
                .WithObject(objectName)
                .WithFile(filePath);

            await _minioClient.GetObjectAsync(getObjectArgs, cancellationToken);
            _logger.LogInformation("File downloaded successfully: {ObjectName} from bucket {BucketName} to {FilePath}", objectName, bucketName, filePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading file {ObjectName} from bucket {BucketName}", objectName, bucketName);
            throw;
        }
    }

    public async Task<Stream> DownloadFileAsync(string bucketName, string objectName, CancellationToken cancellationToken = default)
    {
        MemoryStream? memoryStream = null;
        try
        {
            memoryStream = new MemoryStream();
            
            var getObjectArgs = new GetObjectArgs()
                .WithBucket(bucketName)
                .WithObject(objectName)
                .WithCallbackStream((stream) =>
                {
                    stream.CopyTo(memoryStream);
                    memoryStream.Position = 0;
                });

            await _minioClient.GetObjectAsync(getObjectArgs, cancellationToken);
            _logger.LogInformation("File downloaded successfully as stream: {ObjectName} from bucket {BucketName}", objectName, bucketName);
            
            return memoryStream;
        }
        catch (Exception ex)
        {
            memoryStream?.Dispose();
            _logger.LogError(ex, "Error downloading file as stream {ObjectName} from bucket {BucketName}", objectName, bucketName);
            throw;
        }
    }

    public async Task MoveFileAsync(string bucketName, string sourceObjectName, string destinationBucketName, string destinationObjectName, CancellationToken cancellationToken = default)
    {
        try
        {
            await EnsureBucketExistsAsync(destinationBucketName, cancellationToken);

            var copySourceObjectArgs = new CopySourceObjectArgs()
                .WithBucket(bucketName)
                .WithObject(sourceObjectName);

            var copyObjectArgs = new CopyObjectArgs()
                .WithBucket(destinationBucketName)
                .WithObject(destinationObjectName)
                .WithCopyObjectSource(copySourceObjectArgs);

            await _minioClient.CopyObjectAsync(copyObjectArgs, cancellationToken);

            await DeleteFileAsync(bucketName, sourceObjectName, cancellationToken);

            _logger.LogInformation("File moved successfully from {SourceBucket}/{SourceObject} to {DestBucket}/{DestObject}", 
                bucketName, sourceObjectName, destinationBucketName, destinationObjectName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error moving file from {SourceBucket}/{SourceObject} to {DestBucket}/{DestObject}", 
                bucketName, sourceObjectName, destinationBucketName, destinationObjectName);
            throw;
        }
    }

    public async Task DeleteFileAsync(string bucketName, string objectName, CancellationToken cancellationToken = default)
    {
        try
        {
            var removeObjectArgs = new RemoveObjectArgs()
                .WithBucket(bucketName)
                .WithObject(objectName);

            await _minioClient.RemoveObjectAsync(removeObjectArgs, cancellationToken);
            _logger.LogInformation("File deleted successfully: {ObjectName} from bucket {BucketName}", objectName, bucketName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting file {ObjectName} from bucket {BucketName}", objectName, bucketName);
            throw;
        }
    }

    public async Task<bool> FileExistsAsync(string bucketName, string objectName, CancellationToken cancellationToken = default)
    {
        try
        {
            var statObjectArgs = new StatObjectArgs()
                .WithBucket(bucketName)
                .WithObject(objectName);

            await _minioClient.StatObjectAsync(statObjectArgs, cancellationToken);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public async Task<string> GetPresignedUrlAsync(string bucketName, string objectName, int expiryInSeconds = 604800, CancellationToken cancellationToken = default)
    {
        try
        {
            var presignedGetObjectArgs = new PresignedGetObjectArgs()
                .WithBucket(bucketName)
                .WithObject(objectName)
                .WithExpiry(expiryInSeconds);

            var url = await _minioClient.PresignedGetObjectAsync(presignedGetObjectArgs);
            _logger.LogInformation("Presigned URL generated for {ObjectName} from bucket {BucketName}", objectName, bucketName);
            
            return url;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating presigned URL for {ObjectName} from bucket {BucketName}", objectName, bucketName);
            throw;
        }
    }

    public async Task<string> GetPresignedUploadUrlAsync(string bucketName, string objectName, int expiryInMinutes = 60, CancellationToken cancellationToken = default)
    {
        try
        {
            var presignedPutObjectArgs = new PresignedPutObjectArgs()
                .WithBucket(bucketName)
                .WithObject(objectName)
                .WithExpiry(expiryInMinutes*60);

            var url = await _minioClient.PresignedPutObjectAsync(presignedPutObjectArgs);
            _logger.LogInformation(
                "Presigned upload URL generated — Bucket: {BucketName}, Object: {ObjectName}, ExpirySeconds: {ExpiryInMinutes}",
                bucketName, objectName, expiryInMinutes);

            return url;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating presigned upload URL for {ObjectName} in bucket {BucketName}", objectName, bucketName);
            throw;
        }
    }

    private async Task EnsureBucketExistsAsync(string bucketName, CancellationToken cancellationToken = default)
    {
    }
}
