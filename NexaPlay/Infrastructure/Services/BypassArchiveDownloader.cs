using System.Text.RegularExpressions;

namespace NexaPlay.Infrastructure.Services;

internal sealed class BypassArchiveDownloader(HttpClient http)
{
    internal async Task DownloadAsync(string source, string target, Action<long, long> progress, CancellationToken ct)
    {
        if (!Uri.TryCreate(source, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !string.IsNullOrEmpty(uri.UserInfo))
            throw new InvalidDataException("Link paket bypass tidak valid.");
        var id = Regex.Match(source, @"(?:[?&]id=|/file/d/)([a-zA-Z0-9_-]+)", RegexOptions.None, TimeSpan.FromSeconds(1));
        var driveId = id.Success ? id.Groups[1].Value : "";
        if (driveId.Length > 0 && uri.Host.Equals("drive.google.com", StringComparison.OrdinalIgnoreCase))
            uri = new Uri("https://drive.usercontent.google.com/download?id=" + Uri.EscapeDataString(driveId) + "&export=download&confirm=t");
        for (var confirmation = 0; confirmation < 2; confirmation++)
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentType?.MediaType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true)
            {
                if (confirmation != 0 || driveId.Length == 0) throw new InvalidDataException("Sumber bypass memberikan halaman HTML, bukan arsip.");
                await using var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var html = new MemoryStream();
                var small = new byte[8192];
                int size;
                while (true)
                {
                    using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    idle.CancelAfter(TimeSpan.FromSeconds(60));
                    try { size = await body.ReadAsync(small, idle.Token).ConfigureAwait(false); }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                    { throw new TimeoutException("Konfirmasi unduhan bypass tidak merespons selama 60 detik."); }
                    if (size == 0) break;
                    if (html.Length + size > 256 * 1024) throw new InvalidDataException("Halaman konfirmasi unduhan terlalu besar.");
                    html.Write(small, 0, size);
                }
                uri = OnlineFixArchiveDownloader.ParseConfirmation(System.Text.Encoding.UTF8.GetString(html.ToArray()), driveId);
                continue;
            }
            const long limit = 4L * 1024 * 1024 * 1024;
            var total = response.Content.Headers.ContentLength ?? 0;
            if (total > limit) throw new InvalidDataException("Part bypass melebihi batas 4 GiB.");
            await using var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            var buffer = new byte[81920];
            long read = 0;
            while (true)
            {
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
                idle.CancelAfter(TimeSpan.FromSeconds(60));
                int count;
                try { count = await input.ReadAsync(buffer, idle.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                { throw new TimeoutException("Unduhan bypass tidak merespons selama 60 detik."); }
                if (count == 0) break;
                read += count;
                if (read > limit) throw new InvalidDataException("Part bypass terlalu besar.");
                await output.WriteAsync(buffer.AsMemory(0, count), ct).ConfigureAwait(false);
                progress(read, total);
            }
            if (read == 0 || total > 0 && read != total) throw new InvalidDataException("Unduhan bypass kosong atau terpotong.");
            return;
        }
        throw new InvalidDataException("Konfirmasi unduhan bypass gagal.");
    }
}
