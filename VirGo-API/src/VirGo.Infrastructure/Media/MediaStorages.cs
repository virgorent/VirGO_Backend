using System.Collections.Concurrent;
using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using VirGo.Application.Media;

namespace VirGo.Infrastructure.Media;

/// <summary>S3 privado servido por CloudFront (spec 904). Las fotos se suben directo a S3 con URL prefirmada.</summary>
public sealed class S3MediaStorage(IAmazonS3 s3, string bucket, string baseUrl) : IMediaStorage
{
    public bool IsConfigured => true;

    public Task<string> CreateUploadUrlAsync(string key, string contentType, long size, DateTime expiresAt, CancellationToken cancellationToken = default) =>
        s3.GetPreSignedURLAsync(PresignRequest(bucket, key, contentType, size, expiresAt));

    // El tamaño va firmado: S3 rechaza un PUT con otro Content-Length.
    public static GetPreSignedUrlRequest PresignRequest(string bucket, string key, string contentType, long size, DateTime expiresAt)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = bucket,
            Key = key,
            Verb = HttpVerb.PUT,
            Expires = expiresAt,
            ContentType = contentType,
            Protocol = Protocol.HTTPS
        };
        request.Headers["Content-Length"] = size.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return request;
    }

    public async Task<StoredObject?> ReadHeadAsync(string key, int bytes, CancellationToken cancellationToken = default)
    {
        try
        {
            var metadata = await s3.GetObjectMetadataAsync(bucket, key, cancellationToken);
            var size = metadata.ContentLength;
            if (size == 0) return new StoredObject(0, []);
            using var response = await s3.GetObjectAsync(new GetObjectRequest
            {
                BucketName = bucket,
                Key = key,
                ByteRange = new ByteRange(0, Math.Min(bytes, size) - 1)
            }, cancellationToken);
            using var buffer = new MemoryStream();
            await response.ResponseStream.CopyToAsync(buffer, cancellationToken);
            return new StoredObject(size, buffer.ToArray());
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default) =>
        s3.DeleteObjectAsync(bucket, key, cancellationToken);

    // ListObjectsV2 entrega hasta 1000 llaves por página, el mismo límite de DeleteObjects.
    public async Task DeletePrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var request = new ListObjectsV2Request { BucketName = bucket, Prefix = prefix };
        ListObjectsV2Response page;
        do
        {
            page = await s3.ListObjectsV2Async(request, cancellationToken);
            var objects = page.S3Objects ?? [];
            if (objects.Count > 0)
            {
                await s3.DeleteObjectsAsync(new DeleteObjectsRequest
                {
                    BucketName = bucket,
                    Objects = objects.Select(item => new KeyVersion { Key = item.Key }).ToList(),
                    Quiet = true
                }, cancellationToken);
            }

            request.ContinuationToken = page.NextContinuationToken;
        }
        while (page.IsTruncated == true);
    }

    public async Task PromoteAsync(string pendingKey, string finalKey, CancellationToken cancellationToken = default)
    {
        await s3.CopyObjectAsync(bucket, pendingKey, bucket, finalKey, cancellationToken);
        await s3.DeleteObjectAsync(bucket, pendingKey, cancellationToken);
    }

    public string PublicUrl(string key) => $"{baseUrl.TrimEnd('/')}/{key}";
}

/// <summary>Sin bucket configurado: el endpoint responde 503.</summary>
public sealed class UnconfiguredMediaStorage : IMediaStorage
{
    public bool IsConfigured => false;

    public Task<string> CreateUploadUrlAsync(string key, string contentType, long size, DateTime expiresAt, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Media storage is not configured.");

    public Task<StoredObject?> ReadHeadAsync(string key, int bytes, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Media storage is not configured.");

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Media storage is not configured.");

    public Task DeletePrefixAsync(string prefix, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Media storage is not configured.");

    public Task PromoteAsync(string pendingKey, string finalKey, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Media storage is not configured.");

    public string PublicUrl(string key) => throw new InvalidOperationException("Media storage is not configured.");
}

/// <summary>Almacenamiento en memoria para desarrollo local y pruebas.</summary>
public sealed class InMemoryMediaStorage : IMediaStorage
{
    private readonly ConcurrentDictionary<string, byte[]> objects = new(StringComparer.Ordinal);

    public bool IsConfigured => true;

    public Task<string> CreateUploadUrlAsync(string key, string contentType, long size, DateTime expiresAt, CancellationToken cancellationToken = default) =>
        Task.FromResult($"https://uploads.local.test/{key}?expires={expiresAt:yyyyMMddHHmmss}");

    public Task<StoredObject?> ReadHeadAsync(string key, int bytes, CancellationToken cancellationToken = default) =>
        Task.FromResult(objects.TryGetValue(key, out var data) ? new StoredObject(data.LongLength, data.Take(bytes).ToArray()) : null);

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        objects.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task DeletePrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        foreach (var key in objects.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)))
        {
            objects.TryRemove(key, out _);
        }

        return Task.CompletedTask;
    }

    public Task PromoteAsync(string pendingKey, string finalKey, CancellationToken cancellationToken = default)
    {
        if (objects.TryRemove(pendingKey, out var data)) objects[finalKey] = data;
        return Task.CompletedTask;
    }

    public string PublicUrl(string key) => $"https://media.local.test/{key}";

    /// <summary>Simula el <c>PUT</c> que hace el teléfono.</summary>
    public void Put(string key, byte[] data) => objects[key] = data;

    public bool Contains(string key) => objects.ContainsKey(key);
}
