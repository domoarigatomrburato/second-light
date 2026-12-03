using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace SecondLight.Core.Net;

/// <summary>
/// A download's <c>.part</c> file and the SHA-256 of what it holds, taken while it is written, so the check reads it
/// no second time. Each attempt opens it at an offset: everything after it is dropped, the kept prefix is hashed once
/// from the disk, and every byte written after it joins the hash.
/// </summary>
internal sealed class PartFile(string path) : IDisposable
{
    private const int PrefixBufferSize = 1024 * 1024;

    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    /// <summary>The SHA-256 of what the file holds now, as lowercase hex.</summary>
    public string Sha256 => Convert.ToHexStringLower(_hash.GetCurrentHash());

    /// <summary>Opens the file at an attempt's offset, for <see cref="NetClient.StreamToAsync"/>.</summary>
    public async Task<Stream> OpenAsync(long offset, CancellationToken cancellationToken)
    {
        await using (FileStream kept = new(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, PrefixBufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            kept.SetLength(offset);
            _ = _hash.GetHashAndReset();
            byte[] buffer = new byte[PrefixBufferSize];
            for (int read; (read = await kept.ReadAsync(buffer, cancellationToken)) > 0;)
            {
                _hash.AppendData(buffer, 0, read);
            }
        }
        return new HashedWrites(path, _hash);
    }

    /// <summary>
    /// Puts the finished file on the disk before it is moved into place. Once per download, not per
    /// attempt, so a failed or cancelled attempt does not wait for the disk.
    /// </summary>
    public void FlushToDisk()
    {
        using SafeFileHandle handle = File.OpenHandle(path, FileMode.Open, FileAccess.Write);
        RandomAccess.FlushToDisk(handle);
    }

    public void Dispose() => _hash.Dispose();

    // Write-only: appends to the file and to its hash.
    private sealed class HashedWrites(string path, IncrementalHash hash) : Stream
    {
        private readonly FileStream _file = new(path, FileMode.Append, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous);

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            _file.Write(buffer);
            hash.AppendData(buffer);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await _file.WriteAsync(buffer, cancellationToken);
            hash.AppendData(buffer.Span);
        }

        public override void Flush() => _file.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) => _file.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override async ValueTask DisposeAsync()
        {
            await _file.DisposeAsync();
            await base.DisposeAsync();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _file.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
