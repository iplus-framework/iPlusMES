using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Management.Automation;
using System.Text;

namespace gip.mes.cmdlet.ControlScript
{
    /// <summary>
    /// Checks whether a ZIP archive contains entry names with backslashes instead of
    /// the forward slashes required by the ZIP specification.
    /// </summary>
    [Cmdlet("Zip", "iPlusCheckIsBadPath")]
    [OutputType(typeof(bool))]
    public class iPlusCheckIsBadPathCmdlet : PSCmdlet
    {
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("FullName", "ZipPath")]
        public string Path { get; set; }

        protected override void ProcessRecord()
        {
            string fullPath = ResolveZipPath();
            WriteObject(IPlusZipBadPathHelper.HasBadPaths(fullPath));
        }

        private string ResolveZipPath()
        {
            return IPlusZipBadPathHelper.ResolveZipPath(this, Path);
        }
    }

    /// <summary>
    /// Repairs ZIP entry names by replacing backslashes with forward slashes.
    /// Returns true when the archive was changed and false when no repair was needed.
    /// </summary>
    [Cmdlet("Zip", "iPlusFixBadPath")]
    [OutputType(typeof(bool))]
    public class iPlusFixBadPathCmdlet : PSCmdlet
    {
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ValueFromPipelineByPropertyName = true)]
        [Alias("FullName", "ZipPath")]
        public string Path { get; set; }

        protected override void ProcessRecord()
        {
            string fullPath = IPlusZipBadPathHelper.ResolveZipPath(this, Path);
            WriteObject(IPlusZipBadPathHelper.FixBadPaths(fullPath));
        }
    }

    internal static class IPlusZipBadPathHelper
    {
        internal static string ResolveZipPath(PSCmdlet cmdlet, string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                cmdlet.ThrowTerminatingError(new ErrorRecord(
                    new ArgumentException("The ZIP path cannot be empty.", "Path"),
                    "EmptyZipPath",
                    ErrorCategory.InvalidArgument,
                    path));

            string fullPath;
            try
            {
                fullPath = cmdlet.SessionState.Path.GetUnresolvedProviderPathFromPSPath(path);
            }
            catch (Exception exception)
            {
                cmdlet.ThrowTerminatingError(new ErrorRecord(
                    exception,
                    "CannotResolveZipPath",
                    ErrorCategory.InvalidArgument,
                    path));
                return path;
            }

            if (!File.Exists(fullPath))
                cmdlet.ThrowTerminatingError(new ErrorRecord(
                    new FileNotFoundException("The specified ZIP archive does not exist.", fullPath),
                    "ZipFileNotFound",
                    ErrorCategory.ObjectNotFound,
                    fullPath));

            return fullPath;
        }

        internal static bool HasBadPaths(string zipPath)
        {
            using (FileStream fileStream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (ZipArchive archive = new ZipArchive(fileStream, ZipArchiveMode.Read, false))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (entry.FullName.IndexOf('\\') >= 0)
                        return true;
                }
            }

            return false;
        }

        internal static bool FixBadPaths(string zipPath)
        {
            if (!HasBadPaths(zipPath))
                return false;

            string directory = Path.GetDirectoryName(zipPath);
            if (directory == null)
                directory = Directory.GetCurrentDirectory();

            string temporaryPath = Path.Combine(directory, "." + Path.GetFileName(zipPath) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            string backupPath = Path.Combine(directory, "." + Path.GetFileName(zipPath) + "." + Guid.NewGuid().ToString("N") + ".bak");

            try
            {
                RewriteArchive(zipPath, temporaryPath);
                File.Replace(temporaryPath, zipPath, backupPath);
                DeleteIfExists(backupPath);
                return true;
            }
            catch
            {
                DeleteIfExists(temporaryPath);
                DeleteIfExists(backupPath);
                throw;
            }
        }

        private static void RewriteArchive(string sourcePath, string destinationPath)
        {
            using (FileStream sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (ZipArchive sourceArchive = new ZipArchive(sourceStream, ZipArchiveMode.Read, false, Encoding.UTF8))
            using (FileStream destinationStream = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (ZipArchive destinationArchive = new ZipArchive(destinationStream, ZipArchiveMode.Create, false, Encoding.UTF8))
            {
                HashSet<string> entryNames = new HashSet<string>(StringComparer.Ordinal);

                foreach (ZipArchiveEntry sourceEntry in sourceArchive.Entries)
                {
                    string entryName = sourceEntry.FullName.Replace('\\', '/');
                    if (!entryNames.Add(entryName))
                    {
                        throw new InvalidDataException(
                            "Repair would create duplicate ZIP entry '" + entryName + "'. " +
                            "The archive has been left unchanged.");
                    }

                    ZipArchiveEntry destinationEntry = destinationArchive.CreateEntry(entryName, CompressionLevel.Optimal);
                    CopyLastWriteTime(sourceEntry, destinationEntry);
                    destinationEntry.ExternalAttributes = sourceEntry.ExternalAttributes;

                    if (entryName.EndsWith("/", StringComparison.Ordinal))
                        continue;

                    using (Stream input = sourceEntry.Open())
                    using (Stream output = destinationEntry.Open())
                    {
                        input.CopyTo(output);
                    }
                }
            }
        }

        private static void CopyLastWriteTime(ZipArchiveEntry sourceEntry, ZipArchiveEntry destinationEntry)
        {
            DateTimeOffset lastWriteTime = sourceEntry.LastWriteTime;
            if (lastWriteTime.Year >= 1980 && lastWriteTime.Year <= 2107)
                destinationEntry.LastWriteTime = lastWriteTime;
        }

        private static void DeleteIfExists(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
                // Preserve the original exception from the repair operation.
            }
        }
    }
}
