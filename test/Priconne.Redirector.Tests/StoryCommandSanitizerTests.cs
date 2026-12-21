using System.Collections.Generic;
using Priconne.Redirector.Core.Story;
using Xunit;

namespace Priconne.Redirector.Tests
{
    public sealed class StoryCommandSanitizerTests
    {
        [Theory]
        [InlineData(1, true, false)]
        [InlineData(6, true, true)]
        [InlineData(11, true, false)]
        [InlineData(32, true, false)]
        [InlineData(7, false, false)]
        public void SanitizeCommand_UnescapesQuotesOnExpectedCommandsAndArgs(int cmdNum, bool expectArg0, bool expectArg1)
        {
            var args = new List<string?> { "hello \\\"world\\\"", "second \\\"arg\\\"" };

            StoryCommandSanitizer.SanitizeCommand(cmdNum, args);

            Assert.Equal(expectArg0 ? "hello \"world\"" : "hello \\\"world\\\"", args[0]);
            Assert.Equal(expectArg1 ? "second \"arg\"" : "second \\\"arg\\\"", args[1]);
        }

        [Fact]
        public void SanitizeCommand_RemapsLegacyIdsAndHandlesNullOrShortArgs()
        {
            var args = new List<string?> { "191511", null, "191811" };
            bool changed = StoryCommandSanitizer.SanitizeCommand(99, args);

            Assert.True(changed);
            Assert.Equal("118011", args[0]);
            Assert.Null(args[1]);
            Assert.Equal("118111", args[2]);

            Assert.False(StoryCommandSanitizer.SanitizeCommand(6, null));
            Assert.False(StoryCommandSanitizer.SanitizeCommand(6, new List<string?>()));
            Assert.False(StoryCommandSanitizer.SanitizeCommand(6, new List<string?> { "plain" }));
        }
    }
}
