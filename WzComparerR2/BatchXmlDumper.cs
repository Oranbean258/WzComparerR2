using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using WzComparerR2.WzLib;

namespace WzComparerR2
{
    internal static class BatchXmlDumper
    {
        public const int DefaultMaxDegreeOfParallelism = 6;

        public static IReadOnlyList<BatchXmlDumpItem> CollectItems(Wz_Node selectedNode)
        {
            if (selectedNode == null)
            {
                throw new ArgumentNullException(nameof(selectedNode));
            }

            var items = new List<BatchXmlDumpItem>();
            var usedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var selectedImage = selectedNode.GetValue<Wz_Image>();
            if (selectedImage != null)
            {
                AddImage(items, usedPaths, selectedImage, string.Empty, selectedNode.Text);
            }
            else
            {
                foreach (Wz_Node child in selectedNode.Nodes)
                {
                    CollectItems(child, string.Empty, items, usedPaths);
                }
            }
            return items;
        }

        public static BatchXmlDumpResult Dump(
            IReadOnlyList<BatchXmlDumpItem> items,
            string outputDirectory,
            int maxDegreeOfParallelism,
            Action<BatchXmlDumpProgress> reportProgress,
            CancellationToken cancellationToken)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                throw new ArgumentException("Output directory cannot be empty.", nameof(outputDirectory));
            }
            if (maxDegreeOfParallelism < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxDegreeOfParallelism));
            }

            Directory.CreateDirectory(outputDirectory);
            var errors = new ConcurrentQueue<BatchXmlDumpError>();
            int completed = 0;
            int succeeded = 0;
            bool canceled = false;
            var options = new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = maxDegreeOfParallelism,
            };

            try
            {
                Parallel.ForEach(items, options, item =>
                {
                    options.CancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        string outputFileName = Path.Combine(outputDirectory, item.RelativePath);
                        DumpImage(item.Image, outputFileName, options.CancellationToken);
                        Interlocked.Increment(ref succeeded);
                    }
                    catch (OperationCanceledException) when (options.CancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        errors.Enqueue(new BatchXmlDumpError(item.RelativePath, ex));
                    }
                    finally
                    {
                        int current = Interlocked.Increment(ref completed);
                        reportProgress?.Invoke(new BatchXmlDumpProgress(current, items.Count, item.RelativePath));
                    }
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                canceled = true;
            }

            return new BatchXmlDumpResult(
                items.Count,
                succeeded,
                errors.OrderBy(error => error.RelativePath, StringComparer.OrdinalIgnoreCase).ToArray(),
                canceled);
        }

        private static void CollectItems(
            Wz_Node node,
            string relativeDirectory,
            List<BatchXmlDumpItem> items,
            HashSet<string> usedPaths)
        {
            var image = node.GetValue<Wz_Image>();
            if (image != null)
            {
                AddImage(items, usedPaths, image, relativeDirectory, node.Text);
                return;
            }

            string childDirectory = Path.Combine(relativeDirectory, SanitizePathSegment(node.Text));
            foreach (Wz_Node child in node.Nodes)
            {
                CollectItems(child, childDirectory, items, usedPaths);
            }
        }

        private static void AddImage(
            List<BatchXmlDumpItem> items,
            HashSet<string> usedPaths,
            Wz_Image image,
            string relativeDirectory,
            string imageName)
        {
            string fileName = SanitizePathSegment(imageName) + ".xml";
            string relativePath = Path.Combine(relativeDirectory, fileName);
            if (!usedPaths.Add(relativePath))
            {
                string nameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
                string extension = Path.GetExtension(fileName);
                int suffix = 2;
                do
                {
                    fileName = nameWithoutExtension + "~" + suffix++ + extension;
                    relativePath = Path.Combine(relativeDirectory, fileName);
                }
                while (!usedPaths.Add(relativePath));
            }
            items.Add(new BatchXmlDumpItem(image, relativePath));
        }

        private static string SanitizePathSegment(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "_";
            }

            var invalidChars = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                builder.Append(invalidChars.Contains(c) ? '_' : c);
            }

            string result = builder.ToString().TrimEnd(' ', '.');
            if (result.Length == 0)
            {
                result = "_";
            }

            string deviceName = result.Split('.')[0];
            if (IsReservedDeviceName(deviceName))
            {
                result = "_" + result;
            }
            return result;
        }

        private static bool IsReservedDeviceName(string value)
        {
            if (value.Equals("CON", StringComparison.OrdinalIgnoreCase)
                || value.Equals("PRN", StringComparison.OrdinalIgnoreCase)
                || value.Equals("AUX", StringComparison.OrdinalIgnoreCase)
                || value.Equals("NUL", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (value.Length == 4)
            {
                string prefix = value.Substring(0, 3);
                char suffix = value[3];
                return suffix >= '1' && suffix <= '9'
                    && (prefix.Equals("COM", StringComparison.OrdinalIgnoreCase)
                        || prefix.Equals("LPT", StringComparison.OrdinalIgnoreCase));
            }
            return false;
        }

        private static void DumpImage(Wz_Image image, string outputFileName, CancellationToken cancellationToken)
        {
            bool wasExtracted = image.IsExtracted;
            string outputDirectory = Path.GetDirectoryName(outputFileName);
            string tempFileName = outputFileName + ".tmp";
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                Directory.CreateDirectory(outputDirectory);

                Exception extractError;
                lock (image.WzFile.ReadLock)
                {
                    if (!image.TryExtract(out extractError))
                    {
                        throw new InvalidDataException(
                            "Failed to extract WZ image " + image.Name + ".",
                            extractError);
                    }
                }

                var settings = new XmlWriterSettings
                {
                    CloseOutput = true,
                    Indent = true,
                    Encoding = Encoding.UTF8,
                    CheckCharacters = true,
                    NewLineChars = Environment.NewLine,
                    NewLineOnAttributes = false,
                };
                using (var stream = new FileStream(tempFileName, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = XmlWriter.Create(stream, settings))
                {
                    writer.WriteStartDocument(true);
                    image.Node.DumpAsXml(writer);
                    writer.WriteEndDocument();
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (File.Exists(outputFileName))
                {
                    File.Replace(tempFileName, outputFileName, null);
                }
                else
                {
                    File.Move(tempFileName, outputFileName);
                }
            }
            finally
            {
                if (File.Exists(tempFileName))
                {
                    File.Delete(tempFileName);
                }
                if (!wasExtracted)
                {
                    image.Unextract();
                }
            }
        }
    }

    internal sealed class BatchXmlDumpItem
    {
        public BatchXmlDumpItem(Wz_Image image, string relativePath)
        {
            this.Image = image;
            this.RelativePath = relativePath;
        }

        public Wz_Image Image { get; }
        public string RelativePath { get; }
    }

    internal sealed class BatchXmlDumpProgress
    {
        public BatchXmlDumpProgress(int completed, int total, string relativePath)
        {
            this.Completed = completed;
            this.Total = total;
            this.RelativePath = relativePath;
        }

        public int Completed { get; }
        public int Total { get; }
        public string RelativePath { get; }
    }

    internal sealed class BatchXmlDumpError
    {
        public BatchXmlDumpError(string relativePath, Exception exception)
        {
            this.RelativePath = relativePath;
            this.Exception = exception;
        }

        public string RelativePath { get; }
        public Exception Exception { get; }
    }

    internal sealed class BatchXmlDumpResult
    {
        public BatchXmlDumpResult(int total, int succeeded, IReadOnlyList<BatchXmlDumpError> errors, bool canceled)
        {
            this.Total = total;
            this.Succeeded = succeeded;
            this.Errors = errors;
            this.Canceled = canceled;
        }

        public int Total { get; }
        public int Succeeded { get; }
        public IReadOnlyList<BatchXmlDumpError> Errors { get; }
        public bool Canceled { get; }
    }
}
