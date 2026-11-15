using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.Contracts.AI;

namespace NewaccNet.AI.Platform.Logging
{
    public sealed class FileAiCallLogSink : IAiCallLogSink
    {
        private static readonly SemaphoreSlim _lock = new(1, 1);
        private readonly string _logDirectory;

        public FileAiCallLogSink(string? logDirectory = null)
        {
            if (!string.IsNullOrWhiteSpace(logDirectory))
            {
                _logDirectory = logDirectory;
            }
            else
            {
                var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                _logDirectory = Path.Combine(appData, "NewaccNet", "logs");
            }
        }

        public async Task WriteLogAsync(AiCallLogEntry entry, CancellationToken ct = default)
        {
            if (entry == null) return;

            try
            {
                if (!Directory.Exists(_logDirectory))
                {
                    Directory.CreateDirectory(_logDirectory);
                }

                var fileName = $"ai-calls-{entry.CreatedAt:yyyyMM}.jsonl";
                var filePath = Path.Combine(_logDirectory, fileName);
                var line = JsonSerializer.Serialize(entry) + Environment.NewLine;

                await _lock.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    await File.AppendAllTextAsync(filePath, line, ct).ConfigureAwait(false);
                }
                finally
                {
                    _lock.Release();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FileAiCallLogSink] Lỗi ghi log: {ex.Message}");
            }
        }
    }
}
