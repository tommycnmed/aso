using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace AppCore.Application.Interfaces
{
    public interface IFileService
    {
        Task<string> UploadFileAsync(string bucketName, string objectName, string filePath, string contentType = "application/octet-stream", CancellationToken cancellationToken = default);

        Task<string> UploadFileAsync(string bucketName, string objectName, Stream stream, CancellationToken cancellationToken = default);

        Task DownloadFileAsync(string bucketName, string objectName, string filePath, CancellationToken cancellationToken = default);

        Task<Stream> DownloadFileAsync(string bucketName, string objectName, CancellationToken cancellationToken = default);

        Task MoveFileAsync(string bucketName, string sourceObjectName, string destinationBucketName, string destinationObjectName, CancellationToken cancellationToken = default);

        Task DeleteFileAsync(string bucketName, string objectName, CancellationToken cancellationToken = default);

        Task<bool> FileExistsAsync(string bucketName, string objectName, CancellationToken cancellationToken = default);

        Task<string> GetPresignedUrlAsync(string bucketName, string objectName, int expiryInSeconds = 604800, CancellationToken cancellationToken = default);

        Task<string> GetPresignedUploadUrlAsync(string bucketName, string objectName, int expiryInMinutes = 60, CancellationToken cancellationToken = default);
    }
}
