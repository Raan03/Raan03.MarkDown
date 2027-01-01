using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Raan03.MarkDown.Core
{
    public class MarkDownSectionModel
    {
        public string Section { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public IEnumerable<MarkDownSectionModel> Children { get; set; } = new List<MarkDownSectionModel>();

        public IEnumerable<MarkDownSectionModel> FlattenChildren()
        {
            var children = new List<MarkDownSectionModel>();

            foreach(var child in Children)
            {
                children.Add(child);
                children.AddRange(child.FlattenChildren());
            }

            return children;
        }
    }

    public class MarkDown : IDisposable
    {
        private bool disposedValue;
        private readonly string _filePath;
        /// <summary>
        /// Initializes
        /// </summary>
        /// <param name="filePath">Path to .MD file</param>
        public MarkDown(string filePath)
        {
            ValidateFilePath(filePath);
            _filePath = filePath;
        }

        public async Task<MarkDownSectionModel> SplitAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var contents = await ReadFileAsync(_filePath, cancellationToken);
            var contentsArray = contents.Split(new string[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

            const string poundSign = "# ";
            var rootTitleIndex = Array.FindIndex(contentsArray, d => d.StartsWith(poundSign, StringComparison.Ordinal));

            if (rootTitleIndex < 0)
            {
                return null;
            }

            var root = new MarkDownSectionModel
            {
                Section = contentsArray[rootTitleIndex].Substring(poundSign.Length)
            };

            var remainingArray = contentsArray.Skip(rootTitleIndex + 1).ToList();
            var firstChildIndex = remainingArray.FindIndex(d => d.StartsWith("## ", StringComparison.Ordinal));

            if (firstChildIndex >= 0)
            {
                root.Content = CleanUpText(string.Join(Environment.NewLine, remainingArray.Take(firstChildIndex)));
            }
            else
            {
                root.Content = CleanUpText(string.Join(Environment.NewLine, remainingArray));
            }

            var children = await SplitAsync(remainingArray, 2, cancellationToken);

            if (children != null)
            {
                root.Children = children;
            }

            return root;
        }
        public static async Task<IEnumerable<MarkDownSectionModel>> SplitAsync(List<string> contentsArray, int amountOfPoundSigns = 2, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var poundSign = $"{new string('#', amountOfPoundSigns)} ";
            var models = new List<MarkDownSectionModel>();

            for (var titleIndex = 0; titleIndex < contentsArray.Count; titleIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!contentsArray[titleIndex].StartsWith(poundSign, StringComparison.Ordinal))
                {
                    continue;
                }

                var nextTitleIndex = titleIndex + 1;
                while (nextTitleIndex < contentsArray.Count
                    && !contentsArray[nextTitleIndex].StartsWith(poundSign, StringComparison.Ordinal))
                {
                    nextTitleIndex++;
                }

                var childrenArray = contentsArray.Skip(titleIndex + 1).Take(nextTitleIndex - titleIndex - 1).ToList();
                var childPoundSign = $"{new string('#', amountOfPoundSigns + 1)} ";
                var firstChildIndex = childrenArray.FindIndex(d => d.StartsWith(childPoundSign, StringComparison.Ordinal));
                var directContent = firstChildIndex >= 0
                    ? childrenArray.Take(firstChildIndex).ToList()
                    : childrenArray;

                var model = new MarkDownSectionModel
                {
                    Section = contentsArray[titleIndex].Substring(poundSign.Length),
                    Content = CleanUpText(string.Join(Environment.NewLine, directContent))
                };

                var children = await SplitAsync(childrenArray, amountOfPoundSigns + 1, cancellationToken);
                model.Children = children;
                models.Add(model);

                titleIndex = nextTitleIndex - 1;
            }

            return models;
        }

        private static string CleanUpText(string text)
        {
            /// remove horizontal lines
            text = text.Replace("---", "");
            text = text.Trim();
            return text;
        }

        /// <summary>
        /// Ensures the configured file path exists.
        /// </summary>
        /// <exception cref="IOException">The configured file path does not exist.</exception>
        private static void ValidateFilePath(string filePath)
        {
            if (!File.Exists(filePath))
            {
                throw new IOException($"Supplied filepath '{filePath}' does not exist.");
            }
        }
        /// <summary>
        /// Reads the complete contents of the configured file.
        /// </summary>
        /// <param name="cancellationToken">Propagates notification that the read operation should be canceled.</param>
        /// <returns>A task that represents the asynchronous read operation. The task result contains the file's contents.</returns>
        /// <exception cref="IOException">The configured file does not exist.</exception>
        private static async Task<string> ReadFileAsync(string filePath, CancellationToken cancellationToken = default)
        {
            ValidateFilePath(filePath);

            try
            {
                using (var reader = new StreamReader(File.OpenRead(filePath)))
                {
                    return await reader.ReadToEndAsync();
                }
            }
            catch
            {
                throw;
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // TODO: dispose managed state (managed objects
                }

                // TODO: free unmanaged resources (unmanaged objects) and override finalizer
                // TODO: set large fields to null
                disposedValue = true;
            }
        }

        // // TODO: override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        // ~MarkDown()
        // {
        //     // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
        //     Dispose(disposing: false);
        // }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
