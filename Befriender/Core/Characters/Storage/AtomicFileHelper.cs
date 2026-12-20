namespace Befriender.Core.Characters.Storage;

using System;
using System.IO;
using System.Text.Json;

internal static class AtomicFileHelper {
    public static void WriteAllTextAtomic(string filePath, string content) {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);

        string tempPath = $"{filePath}.tmp";
        string backupPath = $"{filePath}.bak";

        File.WriteAllText(tempPath, content);

        if (File.Exists(filePath)) File.Copy(filePath, backupPath, true);

        File.Move(tempPath, filePath, true);
    }

    public static bool TryReadJsonWithBackup<T>(string filePath, JsonSerializerOptions options, out T? result, out Exception? primaryError) {
        result = default;
        primaryError = null;

        if (File.Exists(filePath)) {
            try {
                string json = File.ReadAllText(filePath);
                result = JsonSerializer.Deserialize<T>(json, options);
                if (result != null) return true;
            }
            catch (Exception ex) {
                primaryError = ex;
            }
        }

        string backupPath = $"{filePath}.bak";
        if (File.Exists(backupPath)) {
            try {
                string backupJson = File.ReadAllText(backupPath);
                result = JsonSerializer.Deserialize<T>(backupJson, options);
                if (result != null) return true;
            }
            catch {
                // Backup is also unreadable; caller handles primaryError
            }
        }

        return false;
    }
}
