namespace Befriender.Core.Characters.Storage;

using System;
using System.IO;
using System.Text;
using System.Text.Json;

internal static class AtomicFileHelper {
    public static void WriteAllTextAtomic(string filePath, string content) {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);

        string tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
        string backupPath = $"{filePath}.bak";

        try {
            byte[] bytes = Encoding.UTF8.GetBytes(content);
            using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (File.Exists(filePath)) File.Copy(filePath, backupPath, true);

            File.Move(tempPath, filePath, true);
        }
        catch {
            try {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
            catch {
                // Best-effort cleanup of temp file
            }
            throw;
        }
    }

    public static string? QuarantineCorruptedFile(string filePath) {
        if (!File.Exists(filePath)) return null;

        try {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            string quarantinePath = $"{filePath}.corrupted.{timestamp}";
            if (File.Exists(quarantinePath)) quarantinePath = $"{quarantinePath}.{Guid.NewGuid():N}";

            File.Move(filePath, quarantinePath);
            return quarantinePath;
        }
        catch {
            return null;
        }
    }

    public static bool TryReadJsonWithBackup<T>(string filePath, JsonSerializerOptions options, out T? result, out Exception? primaryError, out bool recoveredFromBackup) {
        result = default;
        primaryError = null;
        recoveredFromBackup = false;
        bool primaryUnreadable = false;

        if (File.Exists(filePath)) {
            try {
                string json = File.ReadAllText(filePath);
                result = JsonSerializer.Deserialize<T>(json, options);
                if (result != null) return true;
                primaryUnreadable = true;
            }
            catch (Exception ex) {
                primaryError = ex;
                primaryUnreadable = true;
            }
        }

        string backupPath = $"{filePath}.bak";
        if (File.Exists(backupPath)) {
            try {
                string backupJson = File.ReadAllText(backupPath);
                result = JsonSerializer.Deserialize<T>(backupJson, options);
                if (result != null) {
                    recoveredFromBackup = true;
                    return true;
                }
            }
            catch {
                // Backup is also unreadable; caller handles primaryError
            }
        }

        // Preserve unreadable primary instead of letting a subsequent Save() overwrite .bak with corrupted bytes
        if (primaryUnreadable) {
            QuarantineCorruptedFile(filePath);
        }

        return false;
    }
}
