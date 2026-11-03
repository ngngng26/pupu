using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace TaskPupu.Core.Services
{
    public sealed class ScorePreviewInfo
    {
        public string ThumbnailPath { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Composer { get; set; } = string.Empty;
        public string Arranger { get; set; } = string.Empty;

        public string Summary
        {
            get
            {
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(Title)) parts.Add("作品：" + Title.Trim());
                if (!string.IsNullOrWhiteSpace(Composer)) parts.Add("作曲：" + Composer.Trim());
                if (!string.IsNullOrWhiteSpace(Arranger)) parts.Add("编曲：" + Arranger.Trim());
                return parts.Count == 0 ? "乐谱" : string.Join(" · ", parts);
            }
        }
    }

    /// <summary>
    /// Reads the first-page thumbnail embedded in MuseScore (.mscz/.mxl) files and
    /// extracts lightweight metadata. The archive itself is never modified.
    /// </summary>
    public static class ScorePreviewService
    {
        private static readonly HashSet<string> ScoreExtensions = new HashSet<string>(
            new[] { ".mscz", ".mscx", ".mxl", ".musicxml", ".mid", ".midi" },
            StringComparer.OrdinalIgnoreCase);

        public static bool IsScorePath(string path)
        {
            return !string.IsNullOrWhiteSpace(path) && ScoreExtensions.Contains(Path.GetExtension(path));
        }

        public static string GetThumbnailPath(string sourcePath, string dataRoot)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath) ||
                string.IsNullOrWhiteSpace(dataRoot))
            {
                return string.Empty;
            }

            var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
            if (extension != ".mscz" && extension != ".mxl")
            {
                return string.Empty;
            }

            try
            {
                var file = new FileInfo(sourcePath);
                var target = BuildThumbnailPath(file, dataRoot);
                if (File.Exists(target) && new FileInfo(target).Length > 0)
                {
                    return target;
                }

                using (var archive = ZipFile.OpenRead(sourcePath))
                {
                    return ExtractThumbnail(FindThumbnail(archive), target);
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        public static ScorePreviewInfo GetPreview(string sourcePath, string dataRoot)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath) ||
                string.IsNullOrWhiteSpace(dataRoot))
            {
                return null;
            }

            try
            {
                var info = new ScorePreviewInfo();
                var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
                if (extension == ".mscx")
                {
                    using (var stream = File.OpenRead(sourcePath))
                    {
                        ReadMuseScoreMetadata(stream, info);
                    }
                }
                else if (extension == ".musicxml")
                {
                    using (var stream = File.OpenRead(sourcePath))
                    {
                        ReadMusicXmlMetadata(stream, info);
                    }
                }
                else if (extension == ".mscz" || extension == ".mxl")
                {
                    info.ThumbnailPath = GetThumbnailPath(sourcePath, dataRoot);
                    using (var archive = ZipFile.OpenRead(sourcePath))
                    {
                        var scoreEntry = archive.Entries.FirstOrDefault(x =>
                            x.FullName.EndsWith(".mscx", StringComparison.OrdinalIgnoreCase));
                        if (scoreEntry != null)
                        {
                            using (var stream = scoreEntry.Open())
                            {
                                ReadMuseScoreMetadata(stream, info);
                            }
                        }
                        else
                        {
                            var musicXmlEntry = archive.Entries.FirstOrDefault(x =>
                                (x.FullName.EndsWith(".musicxml", StringComparison.OrdinalIgnoreCase) ||
                                 x.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) &&
                                !x.FullName.StartsWith("META-INF/", StringComparison.OrdinalIgnoreCase));
                            if (musicXmlEntry != null)
                            {
                                using (var stream = musicXmlEntry.Open())
                                {
                                    ReadMusicXmlMetadata(stream, info);
                                }
                            }
                        }
                    }
                }

                return info;
            }
            catch
            {
                return null;
            }
        }

        private static ZipArchiveEntry FindThumbnail(ZipArchive archive)
        {
            var normalized = archive.Entries
                .Select(x => new { Entry = x, Name = x.FullName.Replace('\\', '/') })
                .ToList();
            var exact = normalized.FirstOrDefault(x =>
                string.Equals(x.Name, "Thumbnails/thumbnail.png", StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                return exact.Entry;
            }

            return normalized.FirstOrDefault(x =>
                x.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
                x.Name.IndexOf("thumbnail", StringComparison.OrdinalIgnoreCase) >= 0)?.Entry;
        }

        private static string BuildThumbnailPath(FileInfo source, string dataRoot)
        {
            var folder = Path.Combine(dataRoot, "cache", "score-thumbnails");
            var key = source.FullName + "|" + source.Length + "|" + source.LastWriteTimeUtc.Ticks;
            string hash;
            using (var sha = SHA1.Create())
            {
                hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key)))
                    .Replace("-", string.Empty).ToLowerInvariant();
            }

            return Path.Combine(folder, hash + ".png");
        }

        private static string ExtractThumbnail(ZipArchiveEntry entry, string target)
        {
            if (entry == null || entry.Length <= 0)
            {
                return string.Empty;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target) ?? string.Empty);
            entry.ExtractToFile(target, true);
            return target;
        }

        private static void ReadMuseScoreMetadata(Stream stream, ScorePreviewInfo info)
        {
            var document = XDocument.Load(stream);
            foreach (var tag in document.Descendants("metaTag"))
            {
                var name = (string)tag.Attribute("name");
                var value = (tag.Value ?? string.Empty).Trim();
                if (value.Length == 0)
                {
                    continue;
                }

                switch (name)
                {
                    case "workTitle":
                        info.Title = value;
                        break;
                    case "movementTitle":
                        if (string.IsNullOrWhiteSpace(info.Title)) info.Title = value;
                        break;
                    case "composer":
                        info.Composer = value;
                        break;
                    case "arranger":
                        info.Arranger = value;
                        break;
                }
            }
        }

        private static void ReadMusicXmlMetadata(Stream stream, ScorePreviewInfo info)
        {
            var document = XDocument.Load(stream);
            info.Title = document.Descendants("work-title").FirstOrDefault()?.Value?.Trim() ?? string.Empty;
            foreach (var creator in document.Descendants("creator"))
            {
                var type = (string)creator.Attribute("type");
                var value = (creator.Value ?? string.Empty).Trim();
                if (value.Length == 0) continue;
                if (string.Equals(type, "composer", StringComparison.OrdinalIgnoreCase))
                {
                    info.Composer = value;
                }
                else if (string.Equals(type, "arranger", StringComparison.OrdinalIgnoreCase))
                {
                    info.Arranger = value;
                }
            }
        }
    }
}
