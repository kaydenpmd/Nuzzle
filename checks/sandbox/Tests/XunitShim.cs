// A stand-in for the parts of xUnit 2.9 that Tuner.Core.Tests uses, so the tests
// can run where NuGet can't be reached. Signatures follow xUnit's.
namespace Xunit
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class FactAttribute : Attribute { }

    public sealed class XunitException(string message) : Exception(message);

    public static class Assert
    {
        public static void True(bool condition) => True(condition, null);
        public static void True(bool condition, string? userMessage)
        {
            if (!condition) throw new XunitException(userMessage ?? "Assert.True() Failure");
        }
        public static void False(bool condition) => False(condition, null);
        public static void False(bool condition, string? userMessage)
        {
            if (condition) throw new XunitException(userMessage ?? "Assert.False() Failure");
        }
        public static void Equal<T>(T expected, T actual)
        {
            // xUnit compares two collections item by item, whatever their
            // types, as it does for a list and a collection expression.
            var same = expected is System.Collections.IEnumerable first && actual is System.Collections.IEnumerable second && expected is not string
                ? first.Cast<object?>().SequenceEqual(second.Cast<object?>())
                : EqualityComparer<T>.Default.Equals(expected, actual);
            if (!same)
                throw new XunitException($"Assert.Equal() Failure\n  Expected: {Show(expected)}\n  Actual:   {Show(actual)}");
        }
        public static void Same(object? expected, object? actual)
        {
            if (!ReferenceEquals(expected, actual)) throw new XunitException($"Assert.Same() Failure\n  Expected: {expected}\n  Actual:   {actual}");
        }
        public static void NotSame(object? expected, object? actual)
        {
            if (ReferenceEquals(expected, actual)) throw new XunitException($"Assert.NotSame() Failure: {expected}");
        }
        public static void Empty(System.Collections.IEnumerable collection)
        {
            if (collection.Cast<object?>().Any())
                throw new XunitException($"Assert.Empty() Failure: [{Show(collection)}]");
        }
        public static void Null(object? @object)
        {
            if (@object is not null) throw new XunitException($"Assert.Null() Failure: {@object}");
        }
        public static void Contains<T>(T expected, IEnumerable<T> collection)
        {
            if (!collection.Contains(expected))
                throw new XunitException($"Assert.Contains() Failure: {expected} not in [{string.Join(" | ", collection)}]");
        }
        public static void DoesNotContain<T>(T expected, IEnumerable<T> collection)
        {
            if (collection.Contains(expected))
                throw new XunitException($"Assert.DoesNotContain() Failure: {expected} is in [{string.Join(" | ", collection)}]");
        }
        public static void Contains(string expectedSubstring, string actualString)
        {
            if (!actualString.Contains(expectedSubstring, StringComparison.Ordinal))
                throw new XunitException($"Assert.Contains() Failure\n  Not found: {expectedSubstring}\n  In:        {actualString}");
        }
        private static string? Show(object? value) =>
            value is System.Collections.IEnumerable items and not string ? "[" + string.Join(", ", items.Cast<object?>()) + "]" : value?.ToString();
        public static void EndsWith(string expectedEndString, string actualString)
        {
            if (!actualString.EndsWith(expectedEndString, StringComparison.Ordinal))
                throw new XunitException($"Assert.EndsWith() Failure\n  Expected: {expectedEndString}\n  Actual:   {actualString}");
        }
    }
}
