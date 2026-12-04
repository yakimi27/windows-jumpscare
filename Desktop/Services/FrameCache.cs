using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using Core.ConfigModels;

namespace Desktop
{
    internal class FrameCache
    {
        internal static readonly string[] SupportedImageExtensionList =
        [
            ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".ico", ".webp"
        ];

        private static readonly HashSet<string> SupportedImageExtensions = new(
            SupportedImageExtensionList,
            StringComparer.OrdinalIgnoreCase);

        private List<BitmapImage>? _frames;
        private readonly byte _frameQuantity;
        private readonly short? _decodeWidth;
        private readonly string _entityAssetsPath;
        private readonly bool _isCustom;
        private readonly IReadOnlyList<string>? _customFramePaths;

        public FrameCache(
            byte frameQuantity,
            string entityAssetsPath,
            short? decodeWidth = null,
            IReadOnlyList<string>? customFramePaths = null,
            bool isCustom = false)
        {
            _frameQuantity = frameQuantity;
            _decodeWidth = decodeWidth;
            _entityAssetsPath = entityAssetsPath ?? string.Empty;
            _customFramePaths = customFramePaths;
            _isCustom = isCustom;
        }

        public FrameCache(JumpscareModel.Jumpscare jumpscare, short? decodeWidth = null)
            : this(
                jumpscare.FrameAmount,
                jumpscare.AssetsPath,
                decodeWidth,
                jumpscare.FramePaths,
                jumpscare.IsCustom)
        {
        }

        internal static bool IsSupportedImageFile(string? filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return false;
            var ext = Path.GetExtension(filePath);
            return !string.IsNullOrEmpty(ext) && SupportedImageExtensions.Contains(ext);
        }

        internal static bool TryValidateImageFile(string filePath, out string? errorMessage)
        {
            errorMessage = null;
            if (string.IsNullOrWhiteSpace(filePath))
            {
                errorMessage = "File path is empty.";
                return false;
            }

            if (!File.Exists(filePath))
            {
                errorMessage = $"File not found: '{Path.GetFileName(filePath)}'.";
                return false;
            }

            if (!IsSupportedImageFile(filePath))
            {
                errorMessage = $"Unsupported image format: '{Path.GetExtension(filePath)}'.";
                return false;
            }

            try
            {
                var fileInfo = new FileInfo(filePath);
                if (fileInfo.Length == 0)
                {
                    errorMessage = $"Image file '{Path.GetFileName(filePath)}' is empty.";
                    return false;
                }

                var fullPath = Path.GetFullPath(filePath);
                var uri = new Uri(fullPath, UriKind.Absolute);
                var probe = new BitmapImage();
                probe.BeginInit();
                probe.UriSource = uri;
                probe.CacheOption = BitmapCacheOption.OnLoad;
                probe.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                probe.DecodePixelWidth = 32;
                probe.EndInit();
                probe.Freeze();

                if (probe.PixelWidth <= 0 || probe.PixelHeight <= 0)
                {
                    errorMessage = $"Image '{Path.GetFileName(filePath)}' has invalid dimensions.";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                errorMessage = $"Invalid or corrupted image '{Path.GetFileName(filePath)}': {ex.Message}";
                return false;
            }
        }

        internal static List<string> DiscoverImageFilesInDirectory(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
            {
                return [];
            }

            try
            {
                return Directory
                    .EnumerateFiles(directoryPath)
                    .Where(IsSupportedImageFile)
                    .OrderBy(f => NaturalSortKey(Path.GetFileNameWithoutExtension(f)), StringComparer.OrdinalIgnoreCase)
                    .ThenBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                Trace.TraceError($"Failed to enumerate images in '{directoryPath}': {ex}");
                Debug.WriteLine($"Failed to enumerate images in '{directoryPath}': {ex}");
                return [];
            }
        }

        private static string NaturalSortKey(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            return Regex.Replace(input, @"\d+", match => match.Value.PadLeft(10, '0'));
        }

        public IReadOnlyList<BitmapImage> Acquire()
        {
            if (_frames != null) return _frames;

            _frames = LoadAllFrames();
            return _frames;
        }

        public async Task PreloadAsync()
        {
            if (_frames != null) return;

            await Task.Run(() =>
            {
                _frames = LoadAllFrames();
            });
        }

        private List<BitmapImage> LoadAllFrames()
        {
            var frames = new List<BitmapImage>();

            if (_customFramePaths is { Count: > 0 })
            {
                int maxFrames = _frameQuantity > 0
                    ? Math.Min((int)_frameQuantity, _customFramePaths.Count)
                    : Math.Min((int)byte.MaxValue, _customFramePaths.Count);

                for (int i = 0; i < maxFrames; i++)
                {
                    var frame = CreateFrameFromLocalFile(_customFramePaths[i], i + 1);
                    if (frame != null)
                    {
                        frames.Add(frame);
                    }
                }

                return frames;
            }

            if (string.IsNullOrWhiteSpace(_entityAssetsPath))
            {
                return frames;
            }

            if (!_entityAssetsPath.StartsWith("pack://", StringComparison.OrdinalIgnoreCase))
            {
                bool isExplicitLocal = _isCustom || IsExplicitLocalFilesystemPath(_entityAssetsPath);
                string candidateLocalPath = ResolveLocalPath(_entityAssetsPath);

                if (File.Exists(candidateLocalPath) && IsSupportedImageFile(candidateLocalPath))
                {
                    var frame = CreateFrameFromLocalFile(candidateLocalPath, 1);
                    if (frame != null)
                    {
                        frames.Add(frame);
                    }
                    return frames;
                }

                if (Directory.Exists(candidateLocalPath))
                {
                    var discoveredFiles = DiscoverImageFilesInDirectory(candidateLocalPath);
                    if (discoveredFiles.Count > 0 || isExplicitLocal)
                    {
                        int maxFrames = _frameQuantity > 0
                            ? Math.Min((int)_frameQuantity, discoveredFiles.Count)
                            : Math.Min((int)byte.MaxValue, discoveredFiles.Count);

                        for (int i = 0; i < maxFrames; i++)
                        {
                            var frame = CreateFrameFromLocalFile(discoveredFiles[i], i + 1);
                            if (frame != null)
                            {
                                frames.Add(frame);
                            }
                        }

                        return frames;
                    }
                }

                if (isExplicitLocal)
                {
                    Trace.TraceWarning($"Custom jumpscare path does not exist (missing or moved): '{_entityAssetsPath}'");
                    Debug.WriteLine($"Custom jumpscare path does not exist (missing or moved): '{_entityAssetsPath}'");
                    return frames;
                }
            }

            for (int i = 1; i <= _frameQuantity; i++)
            {
                var frame = CreateFrame(i);
                if (frame != null)
                {
                    frames.Add(frame);
                }
            }

            return frames;
        }

        private static bool IsExplicitLocalFilesystemPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            if (path.StartsWith("pack://", StringComparison.OrdinalIgnoreCase)) return false;

            if (Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.IsFile)
            {
                return true;
            }

            return Path.IsPathRooted(path);
        }

        private static string ResolveLocalPath(string path)
        {
            if (Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.IsFile)
            {
                return uri.LocalPath;
            }

            return Path.IsPathRooted(path)
                ? path
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path);
        }

        private BitmapImage? CreateFrameFromLocalFile(string filePath, int index)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath)) return null;

                string localPath = filePath;
                if (Uri.TryCreate(filePath, UriKind.Absolute, out var existingUri) && existingUri.IsFile)
                {
                    localPath = existingUri.LocalPath;
                }

                if (!File.Exists(localPath))
                {
                    Trace.TraceWarning($"Local jumpscare frame {index} is missing or moved: '{localPath}'");
                    Debug.WriteLine($"Local jumpscare frame {index} is missing or moved: '{localPath}'");
                    return null;
                }

                if (!IsSupportedImageFile(localPath))
                {
                    Trace.TraceWarning($"Local jumpscare frame {index} has unsupported format: '{localPath}'");
                    Debug.WriteLine($"Local jumpscare frame {index} has unsupported format: '{localPath}'");
                    return null;
                }

                var fileUri = new Uri(Path.GetFullPath(localPath), UriKind.Absolute);
                return CreateFrameFromUri(fileUri, isLocalFile: true);
            }
            catch (Exception ex)
            {
                Trace.TraceError($"Failed to load local frame {index} from '{filePath}': {ex}");
                Debug.WriteLine($"Failed to load local frame {index} from '{filePath}': {ex}");
                return null;
            }
        }

        private BitmapImage? CreateFrame(int index)
        {
            try
            {
                string trimmedPath = _entityAssetsPath.Trim('/', '\\').Replace('\\', '/');
                string packUriString = trimmedPath.StartsWith("pack://", StringComparison.OrdinalIgnoreCase)
                    ? $"{trimmedPath}/{index}.png"
                    : $"pack://application:,,,/{trimmedPath}/{index}.png";

                var packUri = new Uri(packUriString, UriKind.Absolute);
                return CreateFrameFromUri(packUri, isLocalFile: false);
            }
            catch (Exception ex)
            {
                Trace.TraceError($"Failed to load frame {index} from '{_entityAssetsPath}': {ex}");
                Debug.WriteLine($"Failed to load frame {index} from '{_entityAssetsPath}': {ex}");
                return null;
            }
        }

        private BitmapImage CreateFrameFromUri(Uri uri, bool isLocalFile)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = uri;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = isLocalFile
                ? BitmapCreateOptions.IgnoreImageCache
                : BitmapCreateOptions.None;
            if (_decodeWidth.HasValue)
                bitmap.DecodePixelWidth = _decodeWidth.Value;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }

        public void Release()
        {
            _frames?.Clear();
            _frames = null;
        }
    }
}
