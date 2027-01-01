namespace Raan03.MarkDown.Core.Tests
{
    [TestClass]
    public sealed class MarkDownTests
    {
        public TestContext TestContext { get; set; }

        [TestMethod]
        public void Constructor_FileDoesNotExist_ThrowsIOException()
        {
            var act = () => new MarkDown("non-existent-filepath");

            Assert.ThrowsExactly<IOException>(act);
        }

        [DataTestMethod]
        [DataRow("")]
        [DataRow("non-existent-filepath")]
        public void Constructor_InvalidFilePath_ThrowsIOException(string filePath)
        {
            var act = () => new MarkDown(filePath);

            Assert.ThrowsExactly<IOException>(act);
        }

        [TestMethod]
        public async Task SplitAsync_SuppliedSampleMd_ReturnsEightRootChildren()
        {
            var markdown = new MarkDown("files/sample.md");

            var result = await markdown.SplitAsync(cancellationToken: TestContext.CancellationToken);

            Assert.IsNotNull(result);
            Assert.AreEqual("Technical Manual: WidgetX 3000", result.Section);
            Assert.HasCount(8, result.Children);
        }

        [TestMethod]
        public async Task SplitAsync_NoLevelOneHeading_ReturnsNull()
        {
            await WithTempMarkdownFileAsync("No heading here\nSome content", async filePath =>
            {
                using var markdown = new MarkDown(filePath);

                var result = await markdown.SplitAsync(TestContext.CancellationToken);

                Assert.IsNull(result);
            });
        }

        [TestMethod]
        [DataRow(new object[] { "# Title\n## Child\nBody", 1 } )]
        [DataRow(new object[] { "# Title\n## Child\n### Body", 2 })]
        [DataRow(new object[] { "# Title\n## Child\n### Body\n## Child2\n### Body 2", 4})]
        public async Task FlattenChildren_SuppliedSampleMd_ReturnsAllContent(string markdownText, int expectedNodes)
        {
            await WithTempMarkdownFileAsync(markdownText, async filePath =>
            {
                using var markdown = new MarkDown(filePath);

                var split = await markdown.SplitAsync(cancellationToken: TestContext.CancellationToken);
                var flattened = split.FlattenChildren();

                Assert.HasCount(expectedNodes, flattened);
            });
        }

        [TestMethod]
        [DataRow("# Title\n## Child\nBody")]
        [DataRow("# Title\r## Child\rBody")]
        [DataRow("# Title\r\n## Child\r\nBody")]
        public async Task SplitAsync_LineEndings_ReturnsChildAndContent(string markdownText)
        {
            await WithTempMarkdownFileAsync(markdownText, async filePath =>
            {
                using var markdown = new MarkDown(filePath);

                var result = await markdown.SplitAsync(TestContext.CancellationToken);

                Assert.IsNotNull(result);
                Assert.AreEqual("Title", result.Section);
                Assert.IsEmpty(result.Content);

                var children = result.Children.ToList();
                Assert.HasCount(1, children);
                Assert.AreEqual("Child", children[0].Section);
                Assert.AreEqual("Body", children[0].Content);
            });
        }

        [TestMethod]
        public async Task SplitAsync_RootContentExcludesChildSections()
        {
            await WithTempMarkdownFileAsync("# Root\nRoot intro\n---\n## One\nOne body", async filePath =>
            {
                using var markdown = new MarkDown(filePath);

                var result = await markdown.SplitAsync(TestContext.CancellationToken);

                Assert.IsNotNull(result);
                Assert.AreEqual("Root intro", result.Content);
                Assert.HasCount(1, result.Children);
            });
        }

        [TestMethod]
        public async Task SplitAsync_NestedSections_PreservesHierarchy()
        {
            await WithTempMarkdownFileAsync(
                "# Root\n## Parent\nParent body\n### Child\nChild body\n### Second Child\nSecond body",
                async filePath =>
                {
                    using var markdown = new MarkDown(filePath);

                    var result = await markdown.SplitAsync(TestContext.CancellationToken);

                    Assert.IsNotNull(result);
                    var parent = result.Children.Single();
                    Assert.AreEqual("Parent", parent.Section);
                    Assert.AreEqual("Parent body", parent.Content);

                    var nestedChildren = parent.Children.ToList();
                    Assert.HasCount(2, nestedChildren);
                    Assert.AreEqual("Child", nestedChildren[0].Section);
                    Assert.AreEqual("Child body", nestedChildren[0].Content);
                    Assert.AreEqual("Second Child", nestedChildren[1].Section);
                    Assert.AreEqual("Second body", nestedChildren[1].Content);
                });
        }

        [TestMethod]
        public async Task SplitAsync_ListWithoutHeadings_ReturnsEmptyList()
        {
            using var markdown = await CreateMarkdownAsync("Plain text\nMore text");

            var result = await MarkDown.SplitAsync(new List<string> { "Plain text", "More text" }, 2, TestContext.CancellationToken);

            Assert.IsEmpty(result);
        }

        [TestMethod]
        public async Task SplitAsync_ListWithSections_CleansAndTrimsContent()
        {
            using var markdown = await CreateMarkdownAsync("# Root");

            var result = await MarkDown.SplitAsync(
                new List<string> { "## One", "", "Text", "---", "## Two", "Second" },
                2,
                TestContext.CancellationToken);

            var models = result.ToList();
            Assert.HasCount(2, models);
            Assert.AreEqual("One", models[0].Section);
            Assert.AreEqual("Text", models[0].Content);
            Assert.AreEqual("Two", models[1].Section);
            Assert.AreEqual("Second", models[1].Content);
        }

        [TestMethod]
        public async Task SplitAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            await WithTempMarkdownFileAsync("# Root", async filePath =>
            {
                using var markdown = new MarkDown(filePath);
                using var cancellation = new CancellationTokenSource();
                await cancellation.CancelAsync();

                await Assert.ThrowsExactlyAsync<OperationCanceledException>(
                    () => markdown.SplitAsync(cancellation.Token));
            });
        }

        [TestMethod]
        public void Dispose_CalledTwice_DoesNotThrow()
        {
            var markdown = new MarkDown("files/sample.md");

            markdown.Dispose();
            markdown.Dispose();
        }

        [TestMethod]
        public void MarkDownSectionModel_DefaultValues_AreInitialized()
        {
            var model = new MarkDownSectionModel();

            Assert.AreEqual(string.Empty, model.Section);
            Assert.AreEqual(string.Empty, model.Content);
            Assert.IsNotNull(model.Children);
            Assert.IsEmpty(model.Children);
        }

        private async Task WithTempMarkdownFileAsync(string contents, Func<string, Task> test)
        {
            var filePath = Path.Combine(Path.GetTempPath(), $"Raan03.MarkDown.{Guid.NewGuid():N}.md");

            try
            {
                await File.WriteAllTextAsync(filePath, contents, TestContext.CancellationToken);
                await test(filePath);
            }
            finally
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
        }

        private async Task<MarkDown> CreateMarkdownAsync(string contents)
        {
            var filePath = Path.Combine(Path.GetTempPath(), $"Raan03.MarkDown.{Guid.NewGuid():N}.md");
            await File.WriteAllTextAsync(filePath, contents, TestContext.CancellationToken);
            return new TempMarkdown(filePath);
        }

        private sealed class TempMarkdown : MarkDown
        {
            private readonly string _filePath;

            public TempMarkdown(string filePath) : base(filePath)
            {
                _filePath = filePath;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);

                if (disposing && File.Exists(_filePath))
                {
                    File.Delete(_filePath);
                }
            }
        }
    }
}
